using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DroneMissionManager.Common;
using DroneMissionManager.Security;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Forms;

// Giriş penceresi. Açılınca veritabanı gerçekten denetlenir (eksik tablo varsa
// oluşturulur); bağlantı kurulmadan giriş düğmesi etkinleşmez.
public sealed class LoginForm : XtraForm
{
    private readonly AuthenticationService authentication = new();
    private readonly LoginScene scene = new();
    private readonly Panel side = new();
    private readonly LoginCard card = new();
    private readonly SvgImageBox emblem = new() { SizeMode = SvgImageSizeMode.Zoom };
    private readonly LabelControl title = new() { Text = "SİSTEME GİRİŞ / SIGN IN" };
    private readonly LabelControl subtitle = new()
    {
        Text = "Devam etmek için kurumsal hesap bilgilerinizle giriş yapın.\nEnter your credentials to access the mission system.",
        AutoSizeMode = LabelAutoSizeMode.None
    };
    private readonly LabelControl userCaption = new() { Text = "Kullanıcı Adı veya E-posta" };
    private readonly LabelControl passwordCaption = new() { Text = "Parola (Password)" };
    private readonly ButtonEdit username = new();
    private readonly ButtonEdit password = new();
    private readonly CheckEdit remember = new() { Text = "Kullanıcı adımı hatırla" };
    private readonly HyperlinkLabelControl forgot = new() { Text = "<href>Şifremi Unuttum</href>" };
    private readonly LabelControl error = new() { AutoSizeMode = LabelAutoSizeMode.None, Visible = false };
    private readonly ActionButton signIn = new() { Text = "Giriş Yap / Sign In  →", Tag = "primary" };
    private readonly LabelControl notice = new() { AutoSizeMode = LabelAutoSizeMode.None, Visible = false };
    private readonly StatusStrip status = new();
    private readonly SimpleButton theme = new();
    private bool ready;
    private bool busy;
    private bool adminCreated;

    // adminCreated: açılış ekranı ilk yönetici hesabını bu çalıştırmada oluşturduysa true.
    public LoginForm(bool adminCreated = false)
    {
        this.adminCreated = adminCreated;
        Text = "DroneMissionManager — Giriş";
        StartPosition = FormStartPosition.CenterScreen;
        Size = UiKit.Scale(1200, 720);
        MinimumSize = UiKit.Scale(960, 620);
        IconOptions.SvgImage = AppIcons.Get(AppIcons.Drone);
        KeyPreview = true;

        username.Properties.NullValuePrompt = "kullanıcı adı veya e-posta";
        password.Properties.NullValuePrompt = "parolanız";
        password.Properties.UseSystemPasswordChar = true;
        AddGlyph(username, AppIcons.User);
        AddGlyph(password, AppIcons.Key);
        password.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Glyph) { ToolTip = "Parolayı göster" });
        password.ButtonClick += (sender, e) =>
        {
            if (e.Button.IsLeft)
                return;
            password.Properties.UseSystemPasswordChar = !password.Properties.UseSystemPasswordChar;
            ShowEye();
        };
        foreach (BaseEdit edit in new BaseEdit[] { username, password })
            edit.EditValueChanged += (sender, e) => HideError();

        forgot.HyperlinkClick += (sender, e) =>
        {
            using ForgotPasswordDialog dialog = new(username.Text);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                password.Text = "";
                password.Focus();
            }
        };
        signIn.Click += async (sender, e) => await SignInAsync();
        theme.Click += (sender, e) => ToggleTheme();
        theme.ToolTip = "Açık / koyu tema";
        status.Retry += async () => await PrepareAsync();

        string? remembered = UserPreferences.LoadUsername();
        username.Text = remembered ?? "";
        remember.Checked = remembered != null;

        card.Controls.AddRange(new Control[]
        {
            emblem, title, subtitle, userCaption, username, passwordCaption, password,
            remember, forgot, error, signIn, notice
        });
        side.Controls.Add(card);
        side.Controls.Add(theme);
        side.Controls.Add(status);
        Controls.Add(scene);
        Controls.Add(side);

        Resize += (sender, e) => Arrange();
        Shown += async (sender, e) =>
        {
            (username.Text.Length == 0 ? username : password).Focus();
            await PrepareAsync();
        };
        ApplyTheme();
        Arrange();
        SetReady(false);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && !busy)
        {
            if (ActiveControl == username || username.ContainsFocus)
                password.Focus();
            else
                _ = SignInAsync();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Veritabanı denetimi ve gerekiyorsa Kullanıcılar tablosunun kurulumu.
    private async Task PrepareAsync()
    {
        string endpoint = DatabaseHealthCheck.Endpoint ?? "bağlantı tanımlı değil";
        status.Show(StatusKind.Warning, "PostgreSQL: bağlanılıyor...", endpoint, false);
        SetReady(false);
        try
        {
            // İstisna arka plan görevinin içinde yakalanır; hata ayıklayıcı kodu durdurmaz.
            (bool created, Exception? failure) = await Task.Run(() =>
            {
                try { return (authentication.Prepare(), (Exception?)null); }
                catch (Exception exception) { return (false, exception); }
            });
            if (IsDisposed)
                return;
            if (failure != null)
            {
                status.Show(StatusKind.Critical, "PostgreSQL: bağlantı yok", endpoint, true);
                ShowError(ErrorMessages.From(failure));
                return;
            }
            created |= adminCreated;
            adminCreated = false;
            status.Show(StatusKind.Good, "PostgreSQL: Bağlı", endpoint, false);
            SetReady(true);
            if (created)
                ShowNotice("İlk yönetici hesabı oluşturuldu. Kullanıcı adı: admin · parola: " +
                           AuthenticationService.DefaultPassword + " — girişten sonra parolayı değiştirin.");
        }
        catch (Exception exception)
        {
            if (IsDisposed)
                return;
            status.Show(StatusKind.Critical, "PostgreSQL: bağlantı yok", endpoint, true);
            ShowError(ErrorMessages.From(exception));
        }
    }

    private async Task SignInAsync()
    {
        if (!ready || busy)
            return;
        busy = true;
        signIn.Text = "Doğrulanıyor...";
        signIn.Enabled = false;
        HideError();
        string login = username.Text, secret = password.Text;
        try
        {
            SignInResult result = await Task.Run(() => authentication.TrySignIn(login, secret));
            if (IsDisposed)
                return;
            if (!result.Succeeded)
            {
                // Hatalı giriş: kullanıcı adı korunur, yalnızca parola seçilir.
                ShowError(result.Error ?? AuthenticationService.WrongCredentials);
                password.Focus();
                password.SelectAll();
                return;
            }
            UserPreferences.SaveUsername(remember.Checked ? Models.User.Normalize(login) : null);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            ShowError(ErrorMessages.From(exception));
            password.Focus();
            password.SelectAll();
        }
        finally
        {
            busy = false;
            if (!IsDisposed)
            {
                signIn.Text = "Giriş Yap / Sign In  →";
                signIn.Enabled = ready;
            }
        }
    }

    private void SetReady(bool value)
    {
        ready = value;
        signIn.Enabled = value && !busy;
    }

    private void ShowError(string message)
    {
        error.Text = "   ⚠  " + message;
        error.Visible = true;
        Arrange();
    }

    private void HideError()
    {
        if (!error.Visible)
            return;
        error.Visible = false;
        Arrange();
    }

    private void ShowNotice(string message)
    {
        notice.Text = "   " + message;
        notice.Visible = true;
        Arrange();
    }

    private void ToggleTheme()
    {
        bool dark = !UiTheme.IsDark;
        AppSkin.Apply(dark);
        UserPreferences.SaveDarkMode(dark);
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        side.BackColor = UiTheme.Workspace;
        card.Invalidate();
        emblem.SvgImage = AppIcons.Get(AppIcons.Shield, UiTheme.Cyan);
        UiTheme.ConfigureLabel(title, 17F, FontStyle.Bold, UiTheme.TextPrimaryDark);
        title.Appearance.Font = AppFonts.Heading(17F);
        UiTheme.ConfigureLabel(subtitle, 9F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        subtitle.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        subtitle.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        foreach (LabelControl caption in new[] { userCaption, passwordCaption })
            UiTheme.ConfigureLabel(caption, 9F, FontStyle.Bold, UiTheme.TextPrimaryDark);
        foreach (BaseEdit edit in new BaseEdit[] { username, password })
            UiTheme.ConfigureInput(edit);
        remember.Properties.Appearance.Font = AppFonts.Body(9F);
        remember.Properties.Appearance.Options.UseFont = true;
        remember.BorderStyle = BorderStyles.NoBorder;
        remember.BackColor = Color.Transparent;
        foreach (ButtonEdit edit in new[] { username, password })
            edit.Properties.Buttons[0].ImageOptions.SvgImage = AppIcons.Get(edit == username ? AppIcons.User : AppIcons.Key);
        ShowEye();
        remember.Properties.Appearance.ForeColor = UiTheme.TextSecondaryDark;
        forgot.Appearance.LinkColor = UiTheme.Cyan;
        Tint(error, UiTheme.Red100, UiTheme.Red600);
        Tint(notice, UiTheme.Blue100, UiTheme.TextPrimaryDark);
        UiTheme.ConfigureButton(signIn, "primary");
        signIn.Appearance.Font = AppFonts.Body(10.5F, FontStyle.Bold);
        UiTheme.ConfigureButton(theme);
        theme.ImageOptions.SvgImage = AppIcons.Get(AppIcons.Theme);
        status.ApplyTheme();
    }

    private void ShowEye()
    {
        EditorButton eye = password.Properties.Buttons[1];
        bool hidden = password.Properties.UseSystemPasswordChar;
        eye.ImageOptions.SvgImage = AppIcons.Get(hidden ? AppIcons.Eye : AppIcons.EyeOff);
        eye.ToolTip = hidden ? "Parolayı göster" : "Parolayı gizle";
    }

    private static void Tint(LabelControl label, Color back, Color fore)
    {
        label.Appearance.BackColor = back;
        label.Appearance.ForeColor = fore;
        label.Appearance.Font = AppFonts.Body(9F);
        label.Appearance.Options.UseBackColor = label.Appearance.Options.UseForeColor = label.Appearance.Options.UseFont = true;
        label.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        label.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
    }

    private static void AddGlyph(ButtonEdit edit, string icon)
    {
        edit.Properties.Buttons.Clear();
        edit.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Glyph) { IsLeft = true, Enabled = false });
        edit.Properties.Buttons[0].ImageOptions.SvgImage = AppIcons.Get(icon);
        edit.Properties.Buttons[0].ImageOptions.SvgImageSize = new Size(18, 18);
    }

    // Sağ yarı: ortalanmış kart; dar pencerede sağ panel en az kart genişliğindedir.
    private void Arrange()
    {
        int s(int value) => UiKit.Scale(value);
        // Yerleşim elle hesaplanır: dar pencerede sahne daralır, giriş kartı hiç kesilmez.
        int sideWidth = Math.Min(ClientSize.Width, Math.Max(s(470), (int)(ClientSize.Width * 0.46)));
        side.Bounds = new Rectangle(ClientSize.Width - sideWidth, 0, sideWidth, ClientSize.Height);
        scene.Bounds = new Rectangle(0, 0, ClientSize.Width - sideWidth, ClientSize.Height);
        int width = Math.Min(s(430), side.Width - s(40));
        int x = s(32), inner = width - s(64), y = s(28);

        emblem.Bounds = new Rectangle((width - s(64)) / 2, y, s(64), s(64));
        y += s(76);
        title.Location = new Point((width - title.Width) / 2, y);
        y += title.Height + s(8);
        subtitle.Bounds = new Rectangle(x - s(8), y, inner + s(16), s(38));
        y += s(52);
        foreach (var (caption, edit) in new (LabelControl, ButtonEdit)[] { (userCaption, username), (passwordCaption, password) })
        {
            caption.Location = new Point(x, y);
            y += caption.Height + s(6);
            edit.Bounds = new Rectangle(x, y, inner, s(40));
            y += s(52);
        }
        remember.Location = new Point(x - 2, y);
        remember.Width = inner / 2 + s(30);
        forgot.Location = new Point(x + inner - forgot.Width, y + 2);
        y += s(32);
        if (error.Visible)
        {
            error.Bounds = new Rectangle(x, y, inner, s(44));
            y += s(52);
        }
        signIn.Bounds = new Rectangle(x, y, inner, s(46));
        y += s(58);
        if (notice.Visible)
        {
            notice.Bounds = new Rectangle(x, y, inner, s(58));
            y += s(66);
        }
        card.Size = new Size(width, y + s(10));
        int free = side.Height - status.Height;
        card.Location = new Point((side.Width - width) / 2, Math.Max(s(46), (free - card.Height) / 2));
        theme.Bounds = new Rectangle(side.Width - s(48), s(12), s(34), s(34));
        status.Width = side.Width;
    }

    // Yarı saydam görünümlü kart (koyu temada üst kenarda ince bir parıltı).
    private sealed class LoginCard : Panel
    {
        public LoginCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(UiTheme.Workspace);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = Drawing.RoundedRectangle(bounds, UiKit.Scale(14));
            using SolidBrush fill = new(UiTheme.SurfaceDark);
            using Pen edge = new(UiTheme.BorderDark);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(edge, path);
            if (UiTheme.IsDark)
            {
                using LinearGradientBrush glow = new(new Rectangle(0, 0, Width, 3),
                    Color.FromArgb(0, UiTheme.Cyan), Color.FromArgb(180, UiTheme.Cyan), 0F)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(0, UiTheme.Cyan), Color.FromArgb(180, UiTheme.Cyan), Color.FromArgb(0, UiTheme.Cyan) }, Positions = new[] { 0F, 0.5F, 1F } } };
                e.Graphics.FillRectangle(glow, UiKit.Scale(30), 0, Width - UiKit.Scale(60), 2);
            }
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            e.Control!.BackColor = Color.Transparent;
        }
    }

    // Alt şerit: gerçek veritabanı durumu ve (hata varsa) yeniden deneme bağlantısı.
    private sealed class StatusStrip : Panel
    {
        private readonly Panel dot = new() { Size = new Size(10, 10) };
        private readonly LabelControl text = new();
        private readonly LabelControl detail = new();
        private readonly HyperlinkLabelControl retry = new() { Text = "<href>Yeniden dene</href>", Visible = false };
        private StatusKind kind = StatusKind.Neutral;

        public event Func<Task>? Retry;

        public StatusStrip()
        {
            Dock = DockStyle.Bottom;
            Height = UiKit.Scale(40);
            dot.Paint += (sender, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(BackColor);
                using SolidBrush brush = new(StatusStyle.ColorOf(kind));
                e.Graphics.FillEllipse(brush, 0, 0, dot.Width - 1, dot.Height - 1);
            };
            retry.HyperlinkClick += async (sender, e) => { if (Retry != null) await Retry(); };
            Controls.AddRange(new Control[] { dot, text, detail, retry });
            Resize += (sender, e) => Arrange();
        }

        public void Show(StatusKind value, string message, string where, bool canRetry)
        {
            kind = value;
            text.Text = message;
            detail.Text = where;
            retry.Visible = canRetry;
            dot.Invalidate();
            Arrange();
        }

        public void ApplyTheme()
        {
            BackColor = UiTheme.SurfaceDark;
            UiTheme.ConfigureLabel(text, 8.5F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            UiTheme.ConfigureLabel(detail, 8.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);
            retry.Appearance.LinkColor = UiTheme.Cyan;
            dot.Invalidate();
        }

        private void Arrange()
        {
            int x = UiKit.Scale(18), middle = Height / 2;
            dot.Location = new Point(x, middle - dot.Height / 2);
            text.Location = new Point(x + UiKit.Scale(18), middle - text.Height / 2);
            retry.Location = new Point(text.Right + UiKit.Scale(10), middle - retry.Height / 2);
            detail.Location = new Point(Width - detail.Width - UiKit.Scale(16), middle - detail.Height / 2);
        }
    }
}
