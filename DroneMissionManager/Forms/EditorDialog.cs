using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using DroneMissionManager.Common;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// Kayıt ekleme ve düzenleme penceresi: solda açıklama ve görsel, sağda alanlar.
// Hata olursa pencere kapanmaz; kullanıcının yazdıkları kaybolmaz.
internal sealed class EditorDialog : XtraForm
{
    private readonly LayoutControl fields;
    private readonly Func<bool> save;
    private readonly Dictionary<BaseEdit, object?> original;
    private readonly LabelControl error;
    private bool saved;

    public EditorDialog(EntityText info, bool isNew, LayoutControl fields, Func<bool> save, int height)
    {
        this.fields = fields;
        this.save = save;
        original = fields.Controls.OfType<BaseEdit>().ToDictionary(input => input, input => (object?)input.EditValue);
        string title = isNew ? $"Yeni {info.Name}" : $"{info.Name} Düzenle";

        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        // Küçük ekranda pencere taşmaz; alanlar kendi içinde kaydırılır.
        ClientSize = new Size(880, Math.Min(height, Screen.FromPoint(Cursor.Position).WorkingArea.Height - 120));
        BackColor = UiTheme.SurfaceDark;

        error = CreateLabel("", 9.5F, FontStyle.Bold, UiTheme.Red600);
        error.Dock = DockStyle.Bottom;
        error.Height = 46;
        error.Padding = new Padding(16, 6, 16, 6);
        error.Visible = false;
        error.Appearance.BackColor = UiTheme.Red100;
        error.Appearance.Options.UseBackColor = true;
        error.Appearance.TextOptions.VAlignment = VertAlignment.Center;

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12, 10, 12, 10),
            BackColor = UiTheme.SurfaceDarkElevated
        };
        SimpleButton cancelButton = UiKit.CreateButton("Vazgeç", Close);
        actions.Controls.Add(UiKit.CreateButton("Kaydet", SaveAndClose, "primary"));
        actions.Controls.Add(cancelButton);
        CancelButton = cancelButton;

        fields.Dock = DockStyle.Fill;
        Panel right = new() { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 4), BackColor = UiTheme.SurfaceDark };
        right.Controls.Add(fields);

        Controls.Add(right);
        Controls.Add(error);
        Controls.Add(actions);
        Controls.Add(CreateInfoSide(title, info));
    }

    private static Panel CreateInfoSide(string title, EntityText info)
    {
        Panel side = new()
        {
            Dock = DockStyle.Left,
            Width = 300,
            Padding = new Padding(24, 26, 24, 20),
            BackColor = UiTheme.Navy950
        };
        SvgImageBox picture = new()
        {
            Dock = DockStyle.Top,
            Height = info.Image == AppIcons.DroneImage ? 160 : 90,
            SvgImage = AppIcons.Get(info.Image),
            SizeMode = SvgImageSizeMode.Squeeze,
            BackColor = UiTheme.Navy950
        };
        LabelControl heading = CreateLabel(title, 17F, FontStyle.Bold, Color.White);
        heading.Dock = DockStyle.Top;
        heading.Height = 58;
        heading.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        LabelControl text = CreateLabel(info.Hint, 9.75F, FontStyle.Regular, Color.FromArgb(180, 196, 216));
        text.Dock = DockStyle.Fill;

        side.Controls.Add(text);
        side.Controls.Add(heading);
        side.Controls.Add(picture);
        return side;
    }

    private static LabelControl CreateLabel(string text, float size, FontStyle style, Color color)
    {
        LabelControl label = new() { Text = text, AutoSizeMode = LabelAutoSizeMode.None };
        UiTheme.ConfigureLabel(label, size, style, color);
        label.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        label.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        label.Appearance.Options.UseTextOptions = true;
        return label;
    }

    private void SaveAndClose()
    {
        try
        {
            if (!save())
                return;
            saved = true;
            DialogResult = DialogResult.OK;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine(exception);
            error.Text = ErrorMessages.From(exception);
            ShowErrorArea();
            if (exception is not InputValidationException)
                SessionJournal.Error(error.Text);
        }
    }

    // Mesaj alanları örtmesin diye pencere mesaj kadar uzar.
    private void ShowErrorArea()
    {
        if (error.Visible)
            return;
        error.Visible = true;
        Height += error.Height;
    }

    // Kaydedilmemiş değişiklik varsa pencere sessizce kapanmaz.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        bool changed = original.Any(item => !Equals(item.Key.EditValue, item.Value));
        if (!saved && changed && !UiKit.ConfirmWarning("Kaydedilmemiş Değişiklikler",
                "Yaptığınız değişiklikler kaydedilmedi. Pencere kapatılsın mı?"))
            e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            fields.Parent?.Controls.Remove(fields);   // alanlar sayfaya aittir, tekrar kullanılır
        base.Dispose(disposing);
    }
}
