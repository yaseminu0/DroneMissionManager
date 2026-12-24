using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Common;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// Açılır listede görünen metin ile kaydedilen değeri ayırır (generic).
public sealed record Choice<T>(T Value, string Text)
{
    public override string ToString() => Text;
}

// Tüm ekranlarda ortak DevExpress ayarları.
internal static class UiKit
{
    private static readonly float ScreenScale = ReadScreenScale();

    // Tasarım ölçüsünü Windows ekran ölçeğine (%125, %150) uyarlar.
    public static int Scale(int pixels) => (int)Math.Round(pixels * ScreenScale);
    public static Size Scale(int width, int height) => new(Scale(width), Scale(height));

    private static float ReadScreenScale()
    {
        using Graphics screen = Graphics.FromHwnd(IntPtr.Zero);
        return screen.DpiX / 96F;
    }

    public static (GridControl Grid, GridView View) CreateGrid(IEnumerable<ColumnSpec> columns, bool searchable = true)
    {
        GridControl grid = new() { Dock = DockStyle.Fill };
        grid.BackColor = UiTheme.SurfaceDarkElevated;
        // Arama kutusunu DevExpress sonradan ekler; uygulamanın giriş stili o zaman verilir.
        grid.ControlAdded += (sender, e) =>
            e.Control!.HandleCreated += (panel, args) => UiTheme.ApplyTheme(e.Control, UiTheme.IsDark);
        GridView view = new(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);

        view.OptionsBehavior.Editable = false;
        UiTheme.ConfigureGrid(view);
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsFind.AlwaysVisible = searchable;      // arama kutusu
        view.OptionsView.ShowAutoFilterRow = searchable;  // sütun filtreleri
        view.OptionsFind.FindNullPrompt = "Aramak için yazın...";
        view.OptionsMenu.EnableColumnMenu = false;
        view.OptionsView.ShowFilterPanelMode = DevExpress.XtraGrid.Views.Base.ShowFilterPanelMode.Never;
        SetColumns(view, columns);
        view.CustomDrawCell += (sender, e) =>
        {
            // Boş sütun filtresi hücresinde silik bir "süz..." ipucu görünür.
            if (e.RowHandle == GridControl.AutoFilterRowHandle)
            {
                // Filtre satırı seçili satır gibi boyanmaz.
                e.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
                e.Appearance.ForeColor = UiTheme.TextPrimaryDark;
                if (!string.IsNullOrEmpty(e.DisplayText))
                    return;
                e.DefaultDraw();
                TextRenderer.DrawText(e.Graphics, "süz...", AppFonts.Body(8.5F, FontStyle.Italic),
                    Rectangle.Inflate(e.Bounds, -Scale(6), 0), Color.FromArgb(150, UiTheme.TextSecondaryDark),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                e.Handled = true;
                return;
            }
            if (e.Column.FieldName is "Status" or "EventType" or "State" or "Priority")
                StatusStyle.DrawCell(sender, e);
            else if (e.Column.FieldName is "Battery" or "Elapsed")
                StatusStyle.DrawMeter(e);
        };
        return (grid, view);
    }

    public static void SetColumns(GridView view, IEnumerable<ColumnSpec> columns)
    {
        view.Columns.Clear();

        foreach (ColumnSpec spec in columns)
        {
            var column = view.Columns.AddVisible(spec.Field, spec.Caption);

            column.MinWidth = Scale(48);
            if (spec.Field is "Name" or "Drone" or "Location" or "Mission" or "Model" or "FullName" or "Message" or "Title" or "Email" or "Role")
                column.MinWidth = Scale(120);   // adlar üç harfe inmesin
            if (spec.Field is "Status" or "EventType" or "State" or "Priority")
                column.MinWidth = Scale(118);   // durum etiketi okunabilsin
            // Başlık hiçbir zaman "Uçu..." gibi kesilmez.
            Font header = AppFonts.Body(9.5F, FontStyle.Bold);   // önbellekteki yazı tipi; atılmaz
            column.MinWidth = Math.Max(column.MinWidth, TextRenderer.MeasureText(spec.Caption, header).Width + Scale(26));
            if (spec.Field == "Id")
                column.MaxWidth = Math.Max(column.MinWidth, Scale(64));
            if (spec.IsDate)
            {
                column.DisplayFormat.FormatType = FormatType.DateTime;
                column.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
                column.MinWidth = Scale(132);   // saat bölümü kesilmesin
            }
        }
    }

    public static ComboBoxEdit CreateCombo()
    {
        ComboBoxEdit combo = new();
        combo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        return combo;
    }

    public static ComboBoxEdit CreateCombo(IReadOnlyDictionary<string, string> options)
    {
        ComboBoxEdit combo = CreateCombo();
        Fill(combo, options.Select(o => new Choice<string>(o.Key, o.Value)));
        return combo;
    }

    public static void Fill<T>(ComboBoxEdit combo, IEnumerable<Choice<T>> choices)
    {
        combo.Properties.Items.Clear();
        foreach (Choice<T> choice in choices)
            combo.Properties.Items.Add(choice);
        combo.SelectedIndex = -1;
    }

    public static void Select<T>(ComboBoxEdit combo, T value)
    {
        combo.SelectedIndex = -1;

        for (int i = 0; i < combo.Properties.Items.Count; i++)
        {
            if (combo.Properties.Items[i] is Choice<T> choice &&
                EqualityComparer<T>.Default.Equals(choice.Value, value))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
    }

    public static T? Selected<T>(ComboBoxEdit combo) =>
        combo.SelectedItem is Choice<T> choice ? choice.Value : default;

    public static DateEdit CreateDateTime()
    {
        DateEdit edit = new();
        edit.Properties.Mask.EditMask = "g";
        edit.Properties.Mask.UseMaskAsDisplayFormat = true;
        return edit;
    }

    public static DateTime? ReadDate(DateEdit edit) =>
        edit.EditValue is DateTime value ? value : null;

    public static PanelControl CreateSurfaceCard(Control content)
    {
        PanelControl card = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            BorderStyle = BorderStyles.Simple,
            Tag = "card"
        };
        card.Controls.Add(content);
        content.Dock = DockStyle.Fill;
        UiTheme.ApplyTheme(card, UiTheme.IsDark);
        return card;
    }

    public static PanelControl CreateEmptyState(string title, string detail)
    {
        PanelControl emptyState = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            BorderStyle = BorderStyles.NoBorder
        };
        LabelControl heading = new()
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 30,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        UiTheme.ConfigureLabel(heading, 12F, FontStyle.Bold, UiTheme.TextPrimaryDark);
        LabelControl description = new()
        {
            Text = detail,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        UiTheme.ConfigureLabel(description, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        description.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        description.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        description.Appearance.Options.UseTextOptions = true;
        heading.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        heading.Appearance.Options.UseTextOptions = true;
        emptyState.Controls.Add(description);
        emptyState.Controls.Add(heading);
        UiTheme.ApplyTheme(emptyState, UiTheme.IsDark);
        return emptyState;
    }

    public static SimpleButton CreateButton(string text, Action onClick, string role = "secondary")
    {
        ActionButton button = new() { Text = text, Height = 36, Width = 150 };
        UiTheme.ConfigureButton(button, role);
        button.Click += (sender, e) => onClick();
        return button;
    }

    // Kısa süreli, işi durdurmayan bilgi; ana pencere sağ altta gösterir.
    public static event Action<string>? Notified;

    // Kayıtlar değişince bildirimler ve göstergeler yenilenir.
    public static event Action? DataChanged;

    public static void Notify(string message)
    {
        SessionJournal.Info(message);
        Notified?.Invoke(message);
    }

    public static void RaiseDataChanged() => DataChanged?.Invoke();

    public static void ShowError(Exception exception)
    {
        System.Diagnostics.Debug.WriteLine(exception);
        // Kullanıcı sade iletiyi görür; beklenmeyen hatanın ayrıntısı yalnızca yerel günlüğe yazılır.
        if (exception is not DomainException)
            AppLog.Error(exception, "Arayüz işlemi");
        SessionJournal.Error(ErrorMessages.From(exception));
        ShowDialog(
            "Hata",
            ErrorMessages.From(exception),
            MessageBoxButtons.OK,
            UiTheme.Red600);
    }

    public static void ShowInfo(string message, string title = "Bilgi") =>
        ShowDialog(
            title,
            message,
            MessageBoxButtons.OK,
            UiTheme.Blue600);

    public static void ShowWarning(string message, string title = "Uyarı") =>
        ShowDialog(title, message, MessageBoxButtons.OK, UiTheme.Amber600);

    public static bool Confirm(string message) =>
        ShowDialog(
            "Silme Onayı",
            message,
            MessageBoxButtons.YesNo,
            UiTheme.Amber600) == DialogResult.Yes;

    public static bool ConfirmWarning(string title, string message) =>
        ShowDialog(title, message, MessageBoxButtons.YesNo, UiTheme.Amber600) == DialogResult.Yes;

    private static DialogResult ShowDialog(
        string title,
        string message,
        MessageBoxButtons buttons,
        Color accent)
    {
        using XtraForm dialog = new()
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(500, 220),
            BackColor = UiTheme.Navy900
        };

        PanelControl accentBar = new()
        {
            Dock = DockStyle.Left,
            Width = 6,
            BorderStyle = BorderStyles.NoBorder
        };
        accentBar.Appearance.BackColor = accent;
        accentBar.Appearance.Options.UseBackColor = true;

        LabelControl titleLabel = new()
        {
            Text = title,
            Location = new Point(24, 18),
            AutoSizeMode = LabelAutoSizeMode.None,
            Size = new Size(420, 32)
        };
        UiTheme.ConfigureLabel(titleLabel, 16F, FontStyle.Bold, UiTheme.TextPrimaryDark);

        LabelControl messageLabel = new()
        {
            Text = message,
            Location = new Point(24, 58),
            AutoSizeMode = LabelAutoSizeMode.None,
            Size = new Size(438, 86)
        };
        UiTheme.ConfigureLabel(messageLabel, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        messageLabel.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        messageLabel.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        messageLabel.Appearance.Options.UseTextOptions = true;

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(16, 8, 16, 8),
            BackColor = UiTheme.SurfaceDarkElevated
        };

        DialogResult primaryResult = buttons == MessageBoxButtons.YesNo
            ? DialogResult.Yes
            : DialogResult.OK;

        SimpleButton primary = CreateDialogButton(
            buttons == MessageBoxButtons.YesNo ? "Evet" : "Tamam",
            primaryResult,
            accent == UiTheme.Red600 ? "danger" : accent == UiTheme.Amber600 ? "warning" : "primary");
        actions.Controls.Add(primary);

        if (buttons == MessageBoxButtons.YesNo)
        {
            SimpleButton secondary = CreateDialogButton(
                "Hayır",
                DialogResult.No,
                "secondary");
            actions.Controls.Add(secondary);
        }

        dialog.Controls.Add(accentBar);
        dialog.Controls.Add(titleLabel);
        dialog.Controls.Add(messageLabel);
        dialog.Controls.Add(actions);
        dialog.AcceptButton = primary;
        dialog.CancelButton = buttons == MessageBoxButtons.YesNo
            ? actions.Controls.OfType<SimpleButton>().Last()
            : primary;

        return dialog.ShowDialog();
    }

    private static SimpleButton CreateDialogButton(
        string text,
        DialogResult result,
        string role)
    {
        ActionButton button = new()
        {
            Text = text,
            DialogResult = result,
            Size = new Size(108, 38),
            Margin = new Padding(6, 0, 0, 0)
        };
        UiTheme.ConfigureButton(button, role);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseTextOptions = true;
        return button;
    }

    public static void Export(GridControl grid, string fileName) =>
        SaveFile(fileName, "xlsx", "Excel dosyası", path => grid.ExportToXlsx(path));

    public static void ExportCsv(GridControl grid, string fileName) =>
        SaveFile(fileName, "csv", "CSV dosyası", path => grid.ExportToCsv(path,
            new DevExpress.XtraPrinting.CsvExportOptionsEx { Encoding = System.Text.Encoding.UTF8 }));

    // Kayıt yerini sorar ve dosya hatalarını kullanıcıya açıklar.
    public static void SaveFile(string fileName, string extension, string description, Action<string> save)
    {
        using SaveFileDialog dialog = new()
        {
            FileName = $"{fileName}.{extension}",
            Filter = $"{description}|*.{extension}"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        try
        {
            save(dialog.FileName);
            Notify($"Dosya kaydedildi: {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowInfo("Dosya yazılamadı. Dosya başka bir programda açık olabilir " +
                     "veya klasöre yazma izniniz olmayabilir.");
        }
    }
}
