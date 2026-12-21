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
    public static (GridControl Grid, GridView View) CreateGrid(IEnumerable<ColumnSpec> columns, bool searchable = true)
    {
        GridControl grid = new() { Dock = DockStyle.Fill };
        grid.BackColor = UiTheme.SurfaceDarkElevated;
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
        return (grid, view);
    }

    public static void SetColumns(GridView view, IEnumerable<ColumnSpec> columns)
    {
        view.Columns.Clear();

        foreach (ColumnSpec spec in columns)
        {
            var column = view.Columns.AddVisible(spec.Field, spec.Caption);

            if (spec.IsDate)
            {
                column.DisplayFormat.FormatType = FormatType.DateTime;
                column.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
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
        SimpleButton button = new()
        {
            Text = text,
            Height = 36,
            Width = 150,
            ButtonStyle = BorderStyles.Simple
        };
        UiTheme.ConfigureButton(button, role);
        button.Click += (sender, e) => onClick();
        return button;
    }

    public static void ShowError(Exception exception)
    {
        System.Diagnostics.Debug.WriteLine(exception);
        ShowDialog(
            "Hata",
            ErrorMessages.From(exception),
            MessageBoxButtons.OK,
            UiTheme.Red600);
    }

    public static void ShowInfo(string message) =>
        ShowDialog(
            "Bilgi",
            message,
            MessageBoxButtons.OK,
            UiTheme.Blue600);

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
        SimpleButton button = new()
        {
            Text = text,
            DialogResult = result,
            Size = new Size(108, 38),
            Margin = new Padding(6, 0, 0, 0),
            ButtonStyle = BorderStyles.Simple
        };
        UiTheme.ConfigureButton(button, role);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseTextOptions = true;
        return button;
    }

    public static void Export(GridControl grid, string fileName, bool pdf)
    {
        string extension = pdf ? "pdf" : "xlsx";
        using SaveFileDialog dialog = new()
        {
            FileName = $"{fileName}.{extension}",
            Filter = pdf ? "PDF dosyası|*.pdf" : "Excel dosyası|*.xlsx"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        try
        {
            if (pdf) grid.ExportToPdf(dialog.FileName);
            else grid.ExportToXlsx(dialog.FileName);
            ShowInfo("Dosya kaydedildi.");
        }
        catch (IOException)
        {
            ShowInfo("Dosya yazılamadı. Dosya başka bir programda açık olabilir.");
        }
    }
}
