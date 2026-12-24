using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Security;

namespace DroneMissionManager.Forms;

// Oturumdaki kullanıcının kendi parolasını değiştirmesi. Hata olursa pencere açık kalır.
internal sealed class ChangePasswordDialog : XtraForm
{
    private readonly TextEdit current = Secret();
    private readonly TextEdit next = Secret();
    private readonly TextEdit repeat = Secret();
    private readonly LabelControl error = new() { AutoSizeMode = LabelAutoSizeMode.Vertical, Visible = false };

    private readonly bool mandatory;

    // mandatory: varsayılan parola ya da yönetici tarafından verilen parolayla girişte açılır.
    // Bu modda pencere yeni parola kaydedilmeden kapatılamaz (Vazgeç = oturumu kapat).
    public ChangePasswordDialog(bool mandatory = false)
    {
        this.mandatory = mandatory;
        Text = mandatory ? "Yeni Parola Belirleyin (zorunlu)" : "Parolayı Değiştir";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = UiKit.Scale(420, mandatory ? 360 : 340);
        BackColor = UiTheme.SurfaceDark;

        int y = UiKit.Scale(18), x = UiKit.Scale(22), width = ClientSize.Width - x * 2;
        LabelControl hint = new()
        {
            Text = (mandatory
                ? "Güvenliğiniz için devam etmeden önce kendi parolanızı belirlemelisiniz. "
                : "") + PasswordPolicy.ShortHint + ".",
            AutoSizeMode = LabelAutoSizeMode.Vertical, Width = width, Location = new Point(x, y)
        };
        UiTheme.ConfigureLabel(hint, 9F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        Controls.Add(hint);
        y += UiKit.Scale(mandatory ? 56 : 40);
        foreach (var (caption, edit) in new[] { ("Mevcut parola", current), ("Yeni parola", next), ("Yeni parola (tekrar)", repeat) })
        {
            LabelControl label = new() { Text = caption, Location = new Point(x, y) };
            UiTheme.ConfigureLabel(label, 9F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            edit.Bounds = new Rectangle(x, y + UiKit.Scale(20), width, UiKit.Scale(30));
            UiTheme.ConfigureInput(edit);
            Controls.Add(label);
            Controls.Add(edit);
            y += UiKit.Scale(60);
        }
        error.Width = width;
        error.Location = new Point(x, y - UiKit.Scale(4));
        UiTheme.ConfigureLabel(error, 9F, FontStyle.Regular, UiTheme.Red600);
        Controls.Add(error);

        ActionButton save = new() { Text = "Kaydet", Tag = "primary" };
        SimpleButton cancel = UiKit.CreateButton(mandatory ? "Oturumu Kapat" : "Vazgeç", Close);
        UiTheme.ConfigureButton(save, "primary");
        save.Bounds = new Rectangle(ClientSize.Width - x - UiKit.Scale(120), ClientSize.Height - UiKit.Scale(52), UiKit.Scale(120), UiKit.Scale(36));
        cancel.Bounds = new Rectangle(save.Left - UiKit.Scale(mandatory ? 140 : 110), save.Top, UiKit.Scale(mandatory ? 130 : 100), UiKit.Scale(36));
        save.Click += (sender, e) => Save();
        Controls.Add(save);
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Save()
    {
        try
        {
            new AuthenticationService().ChangePassword(current.Text, next.Text, repeat.Text);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            error.Text = ErrorMessages.From(exception);
            error.Visible = true;
        }
    }

    private static TextEdit Secret()
    {
        TextEdit edit = new();
        edit.Properties.UseSystemPasswordChar = true;
        return edit;
    }
}
