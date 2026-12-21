using DevExpress.XtraEditors;
using DroneMissionManager.Security;

namespace DroneMissionManager.Forms;

// "Şifremi Unuttum": 1) hesaba kod gönderilir, 2) kod ve yeni parola yazılır.
// SMTP tanımlı değilse sahte bir "gönderildi" mesajı yerine ne yapılacağı anlatılır.
internal sealed class ForgotPasswordDialog : XtraForm
{
    private readonly PasswordResetService resets = new();
    private readonly TextEdit login = new();
    private readonly TextEdit code = new();
    private readonly TextEdit next = Secret();
    private readonly TextEdit repeat = Secret();
    private readonly LabelControl message = new() { AutoSizeMode = LabelAutoSizeMode.None, Visible = false };
    private readonly ActionButton send = new() { Text = "Kod Gönder", Tag = "primary" };
    private readonly ActionButton reset = new() { Text = "Parolayı Sıfırla", Tag = "primary" };
    private readonly List<Control> secondStep = new();
    private bool busy;

    public ForgotPasswordDialog(string? knownLogin)
    {
        Text = "Şifremi Unuttum";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = UiKit.Scale(440, 560);
        BackColor = UiTheme.SurfaceDark;
        IconOptions.SvgImage = AppIcons.Get(AppIcons.Key);

        int x = UiKit.Scale(26), width = ClientSize.Width - x * 2, y = UiKit.Scale(22);
        SvgImageBox icon = new()
        {
            SvgImage = AppIcons.Get(AppIcons.Key, UiTheme.Cyan), SizeMode = SvgImageSizeMode.Zoom,
            Bounds = new Rectangle(x, y, UiKit.Scale(36), UiKit.Scale(36))
        };
        LabelControl title = new() { Text = "Parola Sıfırlama", Location = new Point(x + UiKit.Scale(48), y) };
        UiTheme.ConfigureLabel(title, 14F, FontStyle.Bold, UiTheme.TextPrimaryDark);
        title.Appearance.Font = AppFonts.Heading(14F);
        LabelControl lead = new()
        {
            Text = "Hesabınıza tanımlı e-posta adresine tek kullanımlık bir kod gönderilir.",
            AutoSizeMode = LabelAutoSizeMode.Vertical, Width = width - UiKit.Scale(48),
            Location = new Point(x + UiKit.Scale(48), y + UiKit.Scale(28))
        };
        UiTheme.ConfigureLabel(lead, 9F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        Controls.AddRange(new Control[] { icon, title, lead });
        y += UiKit.Scale(78);

        login.Text = knownLogin ?? "";
        login.Properties.NullValuePrompt = "kullanıcı adı veya e-posta";
        y = AddField("1 · Kullanıcı adı veya e-posta", login, x, y, width, null);
        send.Bounds = new Rectangle(x, y, width, UiKit.Scale(40));
        Controls.Add(send);
        y += UiKit.Scale(56);

        code.Properties.NullValuePrompt = "6 haneli kod";
        code.Properties.MaxLength = 6;
        y = AddField("2 · E-postadaki kod", code, x, y, width, secondStep);
        y = AddField("Yeni parola", next, x, y, width, secondStep);
        y = AddField("Yeni parola (tekrar)", repeat, x, y, width, secondStep);
        reset.Bounds = new Rectangle(x, y, width, UiKit.Scale(40));
        Controls.Add(reset);
        secondStep.Add(reset);
        y += UiKit.Scale(52);

        message.Bounds = new Rectangle(x, y, width, UiKit.Scale(64));
        message.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        message.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        message.Padding = new Padding(UiKit.Scale(10), 0, UiKit.Scale(10), 0);
        Controls.Add(message);

        foreach (ActionButton button in new[] { send, reset })
            UiTheme.ConfigureButton(button, "primary");
        send.Click += async (sender, e) => await SendAsync();
        reset.Click += async (sender, e) => await ResetAsync();
        foreach (Control control in secondStep)
            control.Enabled = false;

        if (!PasswordResetService.IsAvailable)
        {
            send.Enabled = false;
            Show(false,
                "E-posta sunucusu (SMTP) bu bilgisayarda tanımlı değil; kod gönderilemez.\n" +
                "Yöneticiniz Kullanıcı Yönetimi sayfasından size yeni parola verebilir. " +
                "E-postayla sıfırlama için DRONE_SMTP_HOST, DRONE_SMTP_USER, DRONE_SMTP_PASSWORD ve DRONE_SMTP_FROM ortam değişkenleri tanımlanmalıdır.");
        }
    }

    private int AddField(string caption, TextEdit edit, int x, int y, int width, List<Control>? group)
    {
        LabelControl label = new() { Text = caption, Location = new Point(x, y) };
        UiTheme.ConfigureLabel(label, 9F, FontStyle.Bold, UiTheme.TextPrimaryDark);
        edit.Bounds = new Rectangle(x, y + UiKit.Scale(22), width, UiKit.Scale(34));
        UiTheme.ConfigureInput(edit);
        Controls.Add(label);
        Controls.Add(edit);
        group?.Add(label);
        group?.Add(edit);
        return y + UiKit.Scale(66);
    }

    private async Task SendAsync()
    {
        if (busy)
            return;
        busy = true;
        send.Text = "Gönderiliyor...";
        string value = login.Text;
        ResetResult result = await Task.Run(() => resets.RequestCode(value));
        busy = false;
        if (IsDisposed)
            return;
        send.Text = "Kodu Yeniden Gönder";
        Show(result.Succeeded, result.Message);
        if (!result.Succeeded)
            return;
        foreach (Control control in secondStep)
            control.Enabled = true;
        code.Focus();
    }

    private async Task ResetAsync()
    {
        if (busy)
            return;
        if (next.Text != repeat.Text)
        {
            Show(false, "Yeni parolalar birbirini tutmuyor.");
            return;
        }
        busy = true;
        string user = login.Text, value = code.Text, password = next.Text;
        ResetResult result = await Task.Run(() => resets.Reset(user, value, password));
        busy = false;
        if (IsDisposed)
            return;
        Show(result.Succeeded, result.Message);
        if (result.Succeeded)
        {
            UiKit.ShowInfo(result.Message, "Parola sıfırlandı");
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private void Show(bool good, string text)
    {
        message.Text = text;
        message.Appearance.BackColor = good ? UiTheme.Green100 : UiTheme.Red100;
        message.Appearance.ForeColor = good ? UiTheme.Green600 : UiTheme.Red600;
        message.Appearance.Font = AppFonts.Body(9F);
        message.Appearance.Options.UseBackColor = message.Appearance.Options.UseForeColor =
            message.Appearance.Options.UseFont = true;
        message.Visible = true;
        // Kutu metnin tamamını gösterecek kadar uzar; pencere de ona göre büyür.
        int inner = message.Width - message.Padding.Horizontal;
        int textHeight = TextRenderer.MeasureText(text, message.Appearance.Font, new Size(inner, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        message.Height = Math.Max(UiKit.Scale(44), textHeight + UiKit.Scale(20));
        ClientSize = new Size(ClientSize.Width, Math.Max(ClientSize.Height, message.Bottom + UiKit.Scale(20)));
    }

    private static TextEdit Secret()
    {
        TextEdit edit = new();
        edit.Properties.UseSystemPasswordChar = true;
        return edit;
    }
}
