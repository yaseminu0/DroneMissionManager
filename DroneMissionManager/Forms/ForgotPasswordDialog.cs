using System.Drawing.Drawing2D;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DroneMissionManager.Security;

namespace DroneMissionManager.Forms;

// "Şifremi Unuttum" üç aşamada ilerler ve her aşamada yalnızca o aşamanın alanları görünür:
//   1) E-posta   2) Doğrulama kodu   3) Yeni parola   (ardından başarı ekranı)
// Süre, bekleme ve deneme sınırlarını PasswordResetService uygular; buradaki sayaçlar yalnızca
// kullanıcıya gösterir. 3. aşama, servisin verdiği doğrulanmış oturum anahtarı olmadan çalışmaz.
// SMTP tanımlı değilse sahte bir "gönderildi" mesajı yerine ne yapılacağı anlatılır.
internal sealed class ForgotPasswordDialog : XtraForm
{
    private static class Palette
    {
        public static readonly Color Deep = Color.FromArgb(7, 14, 27);
        public static readonly Color Field = Color.FromArgb(13, 24, 44);
        public static readonly Color FieldHot = Color.FromArgb(16, 30, 54);
        public static readonly Color Border = Color.FromArgb(44, 64, 92);
        public static readonly Color Cyan = Color.FromArgb(34, 211, 238);
        public static readonly Color Blue = Color.FromArgb(37, 99, 235);
        public static readonly Color Teal = Color.FromArgb(11, 122, 156);
        public static readonly Color Green = Color.FromArgb(34, 197, 94);
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);
        public static readonly Color Ink = Color.FromArgb(244, 247, 251);
        public static readonly Color Silver = Color.FromArgb(190, 206, 222);
        public static readonly Color Muted = Color.FromArgb(148, 163, 184);
        public static readonly Color Dim = Color.FromArgb(100, 116, 139);
    }

    private enum Stage { Email, Code, Password, Done }

    private readonly PasswordResetService resets = new();
    private readonly Stepper stepper = new();
    private readonly Panel[] stages = new Panel[4];
    private readonly System.Windows.Forms.Timer ticker = new() { Interval = 250 };
    private readonly System.Windows.Forms.Timer slide = new() { Interval = 15 };

    // 1. aşama
    private readonly FieldBox emailField = new(secret: false);
    private readonly Label emailHint = SmallLabel(Palette.Red);
    private readonly PrimaryButton sendButton = new() { Text = "Doğrulama Kodu Gönder" };
    private readonly Banner emailBanner = new();

    // 2. aşama
    private readonly Label sentTo = SmallLabel(Palette.Silver);
    private readonly LinkButton changeEmail = new() { Text = "Değiştir" };
    private readonly CodeBox codeBox = new();
    private readonly Label codeStatus = SmallLabel(Palette.Muted);
    private readonly PrimaryButton verifyButton = new() { Text = "Kodu Doğrula" };
    private readonly LinkButton resendLink = new() { Text = "Kodu yeniden gönder", Centered = true };
    private readonly Banner codeBanner = new();

    // 3. aşama
    private readonly Label sessionStatus = SmallLabel(Palette.Muted);
    private readonly FieldBox passwordField = new(secret: true);
    private readonly FieldBox confirmField = new(secret: true);
    private readonly StrengthMeter strength = new();
    private readonly RuleList rules = new();
    private readonly PrimaryButton resetButton = new() { Text = "Parolayı Güncelle" };
    private readonly Banner passwordBanner = new();

    private Stage stage = Stage.Email;
    private string email = "";
    private string? token;
    private DateTimeOffset resendAt;
    private DateTimeOffset? codeExpiresAt;
    private DateTimeOffset? sessionExpiresAt;
    private bool codeUsable;
    private bool sessionLost;
    private bool busy;
    private int slideFrom;
    private DateTime slideStart;

    // Başarılı sıfırlamadan sonra giriş ekranı bu adresi kullanıcı alanına yazar.
    public string? ResetEmail { get; private set; }

    public ForgotPasswordDialog(string? knownLogin)
    {
        Text = "Şifremi Unuttum";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        ClientSize = UiKit.Scale(460, 640);
        BackColor = Palette.Deep;
        IconOptions.SvgImage = AppIcons.Get(AppIcons.Key);
        DoubleBuffered = true;

        stepper.Bounds = new Rectangle(S(28), S(92), ClientSize.Width - S(56), S(58));
        Controls.Add(stepper);

        Rectangle host = new(S(28), S(166), ClientSize.Width - S(56), ClientSize.Height - S(166) - S(14));
        for (int i = 0; i < stages.Length; i++)
        {
            stages[i] = new Panel { Bounds = host, BackColor = Palette.Deep, Visible = false, AutoScroll = true };
            Controls.Add(stages[i]);
        }
        BuildEmailStage(stages[0], knownLogin);
        BuildCodeStage(stages[1]);
        BuildPasswordStage(stages[2]);
        BuildDoneStage(stages[3]);

        ticker.Tick += (sender, e) => Tick();
        slide.Tick += (sender, e) => Slide();
        Shown += (sender, e) =>
        {
            FitToScreen();
            ticker.Start();
            emailField.FocusInput();
        };
        ShowStage(Stage.Email, animate: false);

        if (!PasswordResetService.IsAvailable)
        {
            sendButton.Enabled = false;
            emailBanner.Show(BannerKind.Warning,
                "E-posta sunucusu (SMTP) bu bilgisayarda tanımlı değil; kod gönderilemez. " +
                "Yöneticiniz Kullanıcı Yönetimi sayfasından size yeni parola verebilir. E-postayla sıfırlama için " +
                "DRONE_SMTP_HOST, DRONE_SMTP_USER, DRONE_SMTP_PASSWORD ve DRONE_SMTP_FROM ortam değişkenleri tanımlanmalıdır.");
        }
    }

    // ---- Aşamaların kurulumu -------------------------------------------------------------

    private void BuildEmailStage(Panel panel, string? knownLogin)
    {
        int width = panel.Width - S(4), y = 0;
        y = AddTitle(panel, "E-posta adresinizi girin",
            "Hesabınıza tanımlı e-posta adresine 6 haneli, tek kullanımlık bir doğrulama kodu göndereceğiz.", y, width);
        y = AddCaption(panel, "E-posta adresi", y);
        emailField.Bounds = new Rectangle(0, y, width, S(44));
        emailField.Prompt = "ad@kurum.com";
        emailField.Icon = AppIcons.Send;
        // Giriş ekranında e-posta yazılmışsa hazır gelir; kullanıcı adı yazılmışsa boş kalır.
        if (PasswordResetService.IsValidEmail(knownLogin))
            emailField.Value = PasswordResetService.Normalize(knownLogin);
        emailField.ValueChanged += (sender, e) =>
        {
            emailHint.Text = "";
            emailField.Error = false;
            emailBanner.Hide();
        };
        emailHint.Bounds = new Rectangle(0, y + S(48), width, S(20));
        sendButton.Bounds = new Rectangle(0, y + S(74), width, S(44));
        sendButton.Click += async (sender, e) => await SendAsync(resend: false);
        emailBanner.Bounds = new Rectangle(0, y + S(130), width, 0);
        panel.Controls.AddRange(new Control[] { emailField, emailHint, sendButton, emailBanner });
        AddBackLink(panel, "← Giriş ekranına dön", () => { DialogResult = DialogResult.Cancel; Close(); });
    }

    private void BuildCodeStage(Panel panel)
    {
        int width = panel.Width - S(4), y = 0;
        y = AddTitle(panel, "Doğrulama kodunu girin", "", y, width);
        sentTo.Bounds = new Rectangle(0, S(30), width - S(80), S(22));
        changeEmail.Bounds = new Rectangle(width - S(76), S(30), S(76), S(22));
        changeEmail.Click += (sender, e) => ShowStage(Stage.Email);
        y = S(70);
        codeBox.Bounds = new Rectangle(0, y, width, S(58));
        codeBox.ValueChanged += (sender, e) =>
        {
            codeBanner.Hide();
            UpdateButtons();
        };
        codeStatus.Bounds = new Rectangle(0, y + S(64), width, S(20));
        verifyButton.Bounds = new Rectangle(0, y + S(92), width, S(44));
        verifyButton.Click += async (sender, e) => await VerifyAsync();
        resendLink.Bounds = new Rectangle(0, y + S(144), width, S(24));
        resendLink.Click += async (sender, e) => await SendAsync(resend: true);
        codeBanner.Bounds = new Rectangle(0, y + S(176), width, 0);
        panel.Controls.AddRange(new Control[] { sentTo, changeEmail, codeBox, codeStatus, verifyButton, resendLink, codeBanner });
        AddBackLink(panel, "← Giriş ekranına dön", () => { DialogResult = DialogResult.Cancel; Close(); });
    }

    private void BuildPasswordStage(Panel panel)
    {
        int width = panel.Width - S(4), y = 0;
        y = AddTitle(panel, "Yeni parolanızı belirleyin", "", y, width);
        sessionStatus.Bounds = new Rectangle(0, S(30), width, S(22));
        y = S(60);
        y = AddCaption(panel, "Yeni parola", y);
        passwordField.Bounds = new Rectangle(0, y, width, S(44));
        passwordField.Prompt = "en az 10 karakter";
        y += S(52);
        y = AddCaption(panel, "Yeni parola (tekrar)", y);
        confirmField.Bounds = new Rectangle(0, y, width, S(44));
        confirmField.Prompt = "parolayı tekrar yazın";
        y += S(54);
        strength.Bounds = new Rectangle(0, y, width, S(22));
        y += S(30);
        rules.Bounds = new Rectangle(0, y, width, S(84));
        y += S(92);
        resetButton.Bounds = new Rectangle(0, y, width, S(44));
        resetButton.Click += async (sender, e) => await ResetAsync();
        passwordBanner.Bounds = new Rectangle(0, y + S(54), width, 0);
        foreach (FieldBox field in new[] { passwordField, confirmField })
            field.ValueChanged += (sender, e) => OnPasswordChanged();
        panel.Controls.AddRange(new Control[] { sessionStatus, passwordField, confirmField, strength, rules, resetButton, passwordBanner });
        OnPasswordChanged();
    }

    private void BuildDoneStage(Panel panel)
    {
        int width = panel.Width - S(4);
        SuccessMark mark = new() { Bounds = new Rectangle((width - S(84)) / 2, S(28), S(84), S(84)) };
        Label title = new()
        {
            Text = "Parolanız güncellendi", Font = AppFonts.Heading(15F), ForeColor = Palette.Ink,
            TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, S(128), width, S(32))
        };
        Label detail = new()
        {
            Text = "Yeni parolanızla giriş yapabilirsiniz. Güvenliğiniz için doğrulama oturumu kapatıldı.",
            Font = AppFonts.Body(9.5F), ForeColor = Palette.Muted, TextAlign = ContentAlignment.TopCenter,
            Bounds = new Rectangle(S(10), S(166), width - S(20), S(46))
        };
        PrimaryButton back = new() { Text = "Giriş Ekranına Dön", Bounds = new Rectangle(0, S(232), width, S(44)) };
        back.Click += (sender, e) => { DialogResult = DialogResult.OK; Close(); };
        panel.Controls.AddRange(new Control[] { mark, title, detail, back });
    }

    private int AddTitle(Panel panel, string title, string detail, int y, int width)
    {
        Label heading = new()
        {
            Text = title, Font = AppFonts.Heading(13F), ForeColor = Palette.Ink, AutoSize = false,
            Bounds = new Rectangle(0, y, width, S(28))
        };
        panel.Controls.Add(heading);
        if (detail.Length == 0)
            return y + S(30);
        Label text = new()
        {
            Text = detail, Font = AppFonts.Body(9.25F), ForeColor = Palette.Muted, AutoSize = false,
            Bounds = new Rectangle(0, y + S(30), width, S(40))
        };
        panel.Controls.Add(text);
        return y + S(80);
    }

    private static int AddCaption(Panel panel, string text, int y)
    {
        panel.Controls.Add(new Label
        {
            Text = text, Font = AppFonts.Body(9F, FontStyle.Bold), ForeColor = Palette.Silver,
            AutoSize = false, Bounds = new Rectangle(0, y, panel.Width, S(20))
        });
        return y + S(22);
    }

    private static void AddBackLink(Panel panel, string text, Action action)
    {
        LinkButton link = new()
        {
            Text = text, Bounds = new Rectangle(0, panel.Height - S(30), S(200), S(24))
        };
        link.Click += (sender, e) => action();
        panel.Controls.Add(link);
    }

    private static Label SmallLabel(Color color) => new()
    {
        AutoSize = false, Font = AppFonts.Body(9F), ForeColor = color, BackColor = Color.Transparent
    };

    // ---- Aşamalar arası geçiş -----------------------------------------------------------

    private void ShowStage(Stage next, bool animate = true)
    {
        Stage previous = stage;
        stage = next;
        stepper.Current = (int)next;
        foreach (Panel panel in stages)
            panel.Visible = false;
        Panel target = stages[(int)next];
        slideFrom = animate ? (next >= previous ? S(40) : -S(40)) : 0;
        target.Left = HomeX() + slideFrom;
        target.Visible = true;
        if (animate)
        {
            slideStart = DateTime.UtcNow;
            slide.Start();
        }

        switch (next)
        {
            case Stage.Email:
                token = null;
                emailField.FocusInput();
                break;
            case Stage.Code:
                codeBox.Focus();
                break;
            case Stage.Password:
                passwordField.FocusInput();
                break;
            case Stage.Done:
                passwordField.Value = confirmField.Value = "";
                break;
        }
        Tick();
        UpdateButtons();
    }

    private void Slide()
    {
        double t = Math.Min(1, (DateTime.UtcNow - slideStart).TotalMilliseconds / 220);
        double eased = 1 - Math.Pow(1 - t, 3);
        Panel target = stages[(int)stage];
        target.Left = HomeX() + (int)Math.Round(slideFrom * (1 - eased));
        if (t >= 1)
            slide.Stop();
    }

    private int HomeX() => S(28);

    // ---- Servis çağrıları ---------------------------------------------------------------

    private async Task SendAsync(bool resend)
    {
        if (busy)
            return;
        string address = resend ? email : PasswordResetService.Normalize(emailField.Value);
        if (!PasswordResetService.IsValidEmail(address))
        {
            emailField.Error = true;
            emailHint.Text = "Geçerli bir e-posta adresi yazın (ör. ad@kurum.com).";
            emailField.FocusInput();
            return;
        }

        SetBusy(true, resend ? resendLink : sendButton, "Gönderiliyor…");
        ResetResult result = await Task.Run(() => resets.RequestCode(address));
        SetBusy(false, resend ? resendLink : sendButton, null);
        if (IsDisposed)
            return;

        if (result.RetryAfter is TimeSpan wait)
            resendAt = DateTimeOffset.UtcNow + wait;
        Banner banner = stage == Stage.Code ? codeBanner : emailBanner;
        if (!result.Succeeded)
        {
            banner.Show(BannerKind.Error, result.Message);
            if (stage == Stage.Email && result.Message == PasswordResetService.UnknownEmailMessage)
            {
                emailField.Error = true;     // adres kayıtlı değil: alan kırmızı, düzeltmek için odak
                emailField.FocusInput();
            }
            return;
        }

        email = address;
        codeExpiresAt = result.ExpiresAt;
        codeUsable = true;
        codeBox.Clear();
        sentTo.Text = $"Kod gönderildi: {result.MaskedEmail}";
        if (stage != Stage.Code)
            ShowStage(Stage.Code);
        codeBanner.Show(resend ? BannerKind.Success : BannerKind.Info,
            resend ? "Yeni kod gönderildi. Önceki kod artık geçersiz." : result.Message);
        codeBox.Focus();
    }

    private async Task VerifyAsync()
    {
        if (busy || !codeUsable)
            return;
        if (codeBox.Value.Length != PasswordResetService.CodeLength)
        {
            codeBanner.Show(BannerKind.Error, "Kodun 6 hanesinin tamamını girin.");
            return;
        }

        string code = codeBox.Value, address = email;
        SetBusy(true, verifyButton, "Doğrulanıyor…");
        ResetResult result = await Task.Run(() => resets.VerifyCode(address, code));
        SetBusy(false, verifyButton, null);
        if (IsDisposed)
            return;

        if (!result.Succeeded)
        {
            codeBox.Error = true;
            codeBox.Clear(keepError: true);
            if (result.RequiresNewCode)
                codeUsable = false;
            codeBanner.Show(BannerKind.Error, result.Message);
            UpdateButtons();
            codeBox.Focus();
            return;
        }

        token = result.SessionToken;
        sessionExpiresAt = result.ExpiresAt;
        sessionLost = false;
        codeUsable = false;
        passwordBanner.Show(BannerKind.Success, result.Message);
        ShowStage(Stage.Password);
    }

    private async Task ResetAsync()
    {
        if (busy)
            return;
        if (sessionLost)
        {
            ShowStage(Stage.Email);
            return;
        }
        string password = passwordField.Value, confirmation = confirmField.Value;
        if (PasswordPolicy.FirstProblem(password, confirmation) is string problem)
        {
            passwordBanner.Show(BannerKind.Error, problem);
            return;
        }

        string? session = token;
        SetBusy(true, resetButton, "Kaydediliyor…");
        ResetResult result = await Task.Run(() => resets.ResetPassword(session, password, confirmation));
        SetBusy(false, resetButton, null);
        if (IsDisposed)
            return;

        if (!result.Succeeded)
        {
            if (result.RequiresNewCode)
                LoseSession(result.Message);
            else
                passwordBanner.Show(BannerKind.Error, result.Message);
            UpdateButtons();
            return;
        }

        token = null;
        sessionExpiresAt = null;
        ResetEmail = email;
        ShowStage(Stage.Done);
    }

    private void LoseSession(string message)
    {
        token = null;
        sessionLost = true;
        passwordBanner.Show(BannerKind.Error, message);
        resetButton.Text = "Yeni Kod İste";
        UpdateButtons();
    }

    // ---- Sayaçlar ve düğme durumları ----------------------------------------------------

    private void Tick()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TimeSpan wait = resendAt - now;
        if (!(busy && resendLink.Busy))
            resendLink.Text = wait > TimeSpan.Zero ? $"Kodu yeniden gönder ({Clock(wait)})" : "Kodu yeniden gönder";
        resendLink.Enabled = wait <= TimeSpan.Zero && !busy;

        if (stage == Stage.Code && codeExpiresAt is DateTimeOffset expires)
        {
            TimeSpan left = expires - now;
            if (left > TimeSpan.Zero && codeUsable)
            {
                codeStatus.ForeColor = Palette.Muted;
                codeStatus.Text = $"Kod {Clock(left)} boyunca geçerli · en fazla {PasswordResetService.MaximumAttempts} deneme";
            }
            else
            {
                codeUsable = false;
                codeStatus.ForeColor = Palette.Red;
                codeStatus.Text = left > TimeSpan.Zero ? "Bu kod kullanılamaz. Yeni kod isteyin." : "Kodun süresi doldu. Yeni kod isteyin.";
            }
        }

        if (stage == Stage.Password && sessionExpiresAt is DateTimeOffset ends && !sessionLost)
        {
            TimeSpan left = ends - now;
            if (left > TimeSpan.Zero)
            {
                sessionStatus.ForeColor = left < TimeSpan.FromMinutes(1) ? Palette.Amber : Palette.Muted;
                sessionStatus.Text = $"Kimliğiniz doğrulandı · bu adımı {Clock(left)} içinde tamamlayın";
            }
            else
            {
                sessionStatus.ForeColor = Palette.Red;
                sessionStatus.Text = "Doğrulama oturumunun süresi doldu.";
                LoseSession("Doğrulama oturumunun süresi doldu (5 dakika). Yeni kod isteyin.");
            }
        }
        UpdateButtons();
    }

    private void OnPasswordChanged()
    {
        string password = passwordField.Value, confirmation = confirmField.Value;
        strength.Level = PasswordPolicy.Strength(password);
        rules.Update(password, confirmation);
        confirmField.Error = confirmation.Length > 0 && !string.Equals(password, confirmation, StringComparison.Ordinal);
        passwordField.Error = password.Length > 0 && password.Any(c => !PasswordPolicy.IsAllowed(c));
        // Kullanıcı yazmaya başlayınca eski mesaj kalkar; süresi dolan oturum mesajı kalır.
        if (passwordBanner.Kind != BannerKind.None && !sessionLost)
            passwordBanner.Hide();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        sendButton.Enabled = !busy && PasswordResetService.IsAvailable;
        verifyButton.Enabled = !busy && codeUsable && codeBox.Value.Length == PasswordResetService.CodeLength;
        resetButton.Enabled = !busy && (sessionLost ||
            PasswordPolicy.FirstProblem(passwordField.Value, confirmField.Value) == null);
        changeEmail.Enabled = !busy;
    }

    private void SetBusy(bool value, Control control, string? caption)
    {
        busy = value;
        if (control is PrimaryButton button)
            button.Busy = value ? caption : null;
        if (control is LinkButton link)
        {
            link.Busy = value;
            if (value && caption != null)
                link.Text = caption;
        }
        UseWaitCursor = value;
        UpdateButtons();
    }

    private static string Clock(TimeSpan span)
    {
        int seconds = Math.Max(0, (int)Math.Ceiling(span.TotalSeconds));
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    private void FitToScreen()
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        if (Height > area.Height)
        {
            Height = area.Height;
            Top = area.Top;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = stage == Stage.Done ? DialogResult.OK : DialogResult.Cancel;
            Close();
            return true;
        }
        if (keyData == Keys.Enter && !busy)
        {
            switch (stage)
            {
                case Stage.Email: _ = SendAsync(resend: false); return true;
                case Stage.Code: if (verifyButton.Enabled) _ = VerifyAsync(); return true;
                case Stage.Password: if (resetButton.Enabled) _ = ResetAsync(); return true;
                case Stage.Done: DialogResult = DialogResult.OK; Close(); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Üstte ince camgöbeği ışık şeridi
        using (LinearGradientBrush glow = new(new Rectangle(0, 0, Width, S(3)), Palette.Blue, Palette.Cyan, 0F))
            g.FillRectangle(glow, 0, 0, ClientSize.Width, S(3));

        // Anahtar simgesi ve başlık
        Rectangle badge = new(S(28), S(24), S(44), S(44));
        using (SolidBrush fill = new(Color.FromArgb(40, Palette.Cyan)))
            g.FillEllipse(fill, badge);
        using (Pen ring = new(Color.FromArgb(120, Palette.Cyan), 1.2F))
            g.DrawEllipse(ring, badge);
        int glyph = S(22);
        g.DrawImage(Glyph(AppIcons.Key, Palette.Cyan, glyph), badge.X + (badge.Width - glyph) / 2, badge.Y + (badge.Height - glyph) / 2, glyph, glyph);

        TextRenderer.DrawText(g, "Parola Sıfırlama", AppFonts.Heading(16F), new Point(S(84), S(22)), Palette.Ink, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "DroneMissionManager hesap kurtarma", AppFonts.Body(9F), new Point(S(85), S(50)), Palette.Muted, TextFormatFlags.NoPrefix);

        using Pen line = new(Color.FromArgb(70, Palette.Border));
        g.DrawLine(line, S(28), S(156), ClientSize.Width - S(28), S(156));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ticker.Dispose();
            slide.Dispose();
            token = null;
        }
        base.Dispose(disposing);
    }

    // ---- Ortak çizim yardımcıları -------------------------------------------------------

    private static int S(int pixels) => UiKit.Scale(pixels);

    private static readonly Dictionary<(string, int, int), Image> GlyphCache = new();

    private static Image Glyph(string name, Color color, int size)
    {
        (string, int, int) key = (name, color.ToArgb(), size);
        if (!GlyphCache.TryGetValue(key, out Image? image))
            GlyphCache[key] = image = DevExpress.Utils.Svg.SvgBitmap.Create(AppIcons.Get(name, color))
                .Render(new Size(size, size), null, DefaultBoolean.True, DefaultBoolean.False);
        return image;
    }

    private static GraphicsPath Round(Rectangle bounds, int radius) => Drawing.RoundedRectangle(bounds, radius);

    private static void DrawCheck(Graphics g, RectangleF box, Color color, float width)
    {
        using Pen pen = new(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[]
        {
            new PointF(box.Left + box.Width * 0.22F, box.Top + box.Height * 0.52F),
            new PointF(box.Left + box.Width * 0.42F, box.Top + box.Height * 0.72F),
            new PointF(box.Left + box.Width * 0.78F, box.Top + box.Height * 0.32F)
        });
    }

    // ---- Görsel bileşenler (yalnızca bu pencere kullanır) ------------------------------

    // Üç aşamanın göstergesi: tamamlanan aşama yeşil işaretli, geçerli aşama camgöbeği halkalı.
    private sealed class Stepper : Control
    {
        private static readonly string[] Names = { "E-posta", "Doğrulama", "Yeni Parola" };
        private int current;

        public Stepper()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Deep;
            AccessibleName = "Sıfırlama aşamaları";
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int Current
        {
            get => current;
            set { current = value; AccessibleDescription = $"Aşama {Math.Min(value + 1, 3)} / 3"; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Halka ve parıltı kenarda kesilmesin diye iki yanda pay bırakılır.
            int radius = S(15), top = S(5), inset = radius + S(6);
            float step = (Width - inset * 2F) / (Names.Length - 1);
            float Center(int i) => inset + step * i;

            for (int i = 0; i < Names.Length - 1; i++)
            {
                bool done = current > i;
                using Pen pen = new(done ? Palette.Green : Color.FromArgb(90, Palette.Border), S(2));
                g.DrawLine(pen, Center(i) + radius + S(4), top + radius, Center(i + 1) - radius - S(4), top + radius);
            }

            for (int i = 0; i < Names.Length; i++)
            {
                bool done = current > i, active = current == i;
                RectangleF circle = new(Center(i) - radius, top, radius * 2, radius * 2);
                if (active)
                {
                    using SolidBrush halo = new(Color.FromArgb(40, Palette.Cyan));
                    g.FillEllipse(halo, RectangleF.Inflate(circle, S(4), S(4)));
                }
                using (SolidBrush fill = new(done ? Palette.Green : active ? Color.FromArgb(30, 58, 92) : Palette.Field))
                    g.FillEllipse(fill, circle);
                using (Pen ring = new(done ? Palette.Green : active ? Palette.Cyan : Palette.Border, S(2)))
                    g.DrawEllipse(ring, circle);
                if (done)
                    DrawCheck(g, RectangleF.Inflate(circle, -S(7), -S(7)), Color.White, S(2));
                else
                    TextRenderer.DrawText(g, (i + 1).ToString(), AppFonts.Body(10F, FontStyle.Bold), Rectangle.Round(circle),
                        active ? Palette.Ink : Palette.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                Size size = TextRenderer.MeasureText(Names[i], AppFonts.Body(8.5F, active ? FontStyle.Bold : FontStyle.Regular));
                int x = (int)Center(i) - size.Width / 2;
                x = Math.Clamp(x, 0, Width - size.Width);
                TextRenderer.DrawText(g, Names[i], AppFonts.Body(8.5F, active ? FontStyle.Bold : FontStyle.Regular),
                    new Point(x, top + radius * 2 + S(6)), done ? Palette.Green : active ? Palette.Ink : Palette.Dim, TextFormatFlags.NoPrefix);
            }
        }
    }

    // Yuvarlak köşeli giriş alanı: kenarlıksız TextEdit, isteğe bağlı simge ve göster/gizle düğmesi.
    private sealed class FieldBox : Control
    {
        private readonly TextEdit edit = new();
        private readonly bool secret;
        private bool revealed;
        private bool eyeHot;
        private bool error;
        private string? icon;

        public FieldBox(bool secret)
        {
            this.secret = secret;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Deep;
            edit.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            edit.Properties.Appearance.BackColor = Palette.Field;
            edit.Properties.Appearance.ForeColor = Palette.Ink;
            edit.Properties.Appearance.Font = AppFonts.Body(10.5F);
            edit.Properties.Appearance.Options.UseBackColor = edit.Properties.Appearance.Options.UseForeColor =
                edit.Properties.Appearance.Options.UseFont = true;
            edit.Properties.AppearanceFocused.BackColor = Palette.FieldHot;
            edit.Properties.AppearanceFocused.Options.UseBackColor = true;
            edit.Properties.NullValuePromptShowForEmptyValue = true;
            edit.Properties.UseSystemPasswordChar = secret;
            edit.Properties.MaxLength = secret ? 128 : 254;
            edit.EditValueChanged += (sender, e) => ValueChanged?.Invoke(this, EventArgs.Empty);
            // Odak değişince yalnızca çerçeve yeniden çizilir; görünüm (Appearance) burada değiştirilmez.
            edit.GotFocus += (sender, e) => Invalidate();
            edit.LostFocus += (sender, e) => Invalidate();
            Controls.Add(edit);
            Cursor = Cursors.IBeam;
        }

        public event EventHandler? ValueChanged;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Value
        {
            get => edit.Text ?? "";
            set => edit.Text = value;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Prompt
        {
            get => edit.Properties.NullValuePrompt;
            set { edit.Properties.NullValuePrompt = value; edit.AccessibleName = value; }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? Icon
        {
            get => icon;
            set { icon = value; ArrangeEdit(); Invalidate(); }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Error
        {
            get => error;
            set { if (error != value) { error = value; Invalidate(); } }
        }

        public bool Revealed => revealed;

        // Pencere henüz oluşmadıysa odak, açılışta (Shown) verilir.
        public void FocusInput()
        {
            if (IsHandleCreated)
                BeginInvoke(() => { if (!edit.IsDisposed) edit.Focus(); });
        }

        public void ToggleReveal()
        {
            revealed = !revealed;
            edit.Properties.UseSystemPasswordChar = !revealed;
            Invalidate();
        }

        private Rectangle EyeBounds => new(Width - S(40), (Height - S(32)) / 2, S(32), S(32));

        private void ArrangeEdit()
        {
            int left = S(icon != null ? 40 : 14), right = S(secret ? 46 : 14);
            int height = edit.PreferredSize.Height;
            edit.Bounds = new Rectangle(left, (Height - height) / 2, Math.Max(10, Width - left - right), height);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ArrangeEdit();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (secret && EyeBounds.Contains(e.Location))
                ToggleReveal();
            edit.Focus();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hot = secret && EyeBounds.Contains(e.Location);
            Cursor = hot ? Cursors.Hand : Cursors.IBeam;
            if (hot != eyeHot) { eyeHot = hot; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (eyeHot) { eyeHot = false; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool focused = edit.Focused;
            Rectangle box = new(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Round(box, S(9)))
            {
                using SolidBrush fill = new(focused ? Palette.FieldHot : Palette.Field);
                g.FillPath(fill, path);
                Color border = error ? Palette.Red : focused ? Palette.Cyan : Palette.Border;
                using Pen pen = new(border, focused || error ? 1.6F : 1F);
                g.DrawPath(pen, path);
            }
            if (icon != null)
            {
                int size = S(18);
                g.DrawImage(Glyph(icon, focused ? Palette.Cyan : Palette.Muted, size), S(13), (Height - size) / 2, size, size);
            }
            if (secret)
            {
                Rectangle eye = EyeBounds;
                if (eyeHot)
                {
                    using SolidBrush hover = new(Color.FromArgb(40, Palette.Cyan));
                    g.FillEllipse(hover, eye);
                }
                int size = S(18);
                g.DrawImage(Glyph(revealed ? AppIcons.EyeOff : AppIcons.Eye, eyeHot ? Palette.Cyan : Palette.Silver, size),
                    eye.X + (eye.Width - size) / 2, eye.Y + (eye.Height - size) / 2, size, size);
            }
        }
    }

    // Altı haneli kod girişi: her hane ayrı kutuda; yapıştırma ve geri silme desteklenir.
    private sealed class CodeBox : Control
    {
        private readonly System.Windows.Forms.Timer caret = new() { Interval = 530 };
        private string value = "";
        private bool caretOn = true;
        private bool error;

        public CodeBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Palette.Deep;
            TabStop = true;
            Cursor = Cursors.IBeam;
            AccessibleName = "Doğrulama kodu";
            AccessibleRole = AccessibleRole.Text;
            caret.Tick += (sender, e) => { caretOn = !caretOn; Invalidate(); };
        }

        public event EventHandler? ValueChanged;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Value
        {
            get => value;
            set => SetValue(new string((value ?? "").Where(char.IsAsciiDigit).Take(PasswordResetService.CodeLength).ToArray()));
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Error
        {
            get => error;
            set { error = value; Invalidate(); }
        }

        public void Clear(bool keepError = false)
        {
            bool wasError = error;
            SetValue("");
            error = keepError && wasError;
            Invalidate();
        }

        private void SetValue(string next)
        {
            if (next == value)
                return;
            value = next;
            error = false;
            AccessibleDescription = $"{value.Length} / {PasswordResetService.CodeLength} hane";
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Back or Keys.Delete || base.IsInputKey(keyData);

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (char.IsAsciiDigit(e.KeyChar) && value.Length < PasswordResetService.CodeLength)
                SetValue(value + e.KeyChar);
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Back && value.Length > 0)
                SetValue(value[..^1]);
            else if (e.KeyCode == Keys.Delete)
                SetValue("");
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData is (Keys.Control | Keys.V) or (Keys.Shift | Keys.Insert))
            {
                if (Clipboard.ContainsText())
                    Value = Clipboard.GetText();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); caretOn = true; caret.Start(); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); caret.Stop(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int count = PasswordResetService.CodeLength, gap = S(10);
            int cell = Math.Min((Width - gap * (count - 1)) / count, S(60));
            int left = (Width - (cell * count + gap * (count - 1))) / 2;
            Font digit = AppFonts.Heading(18F);
            for (int i = 0; i < count; i++)
            {
                Rectangle box = new(left + i * (cell + gap), 0, cell, Height - 1);
                bool active = Focused && i == Math.Min(value.Length, count - 1) && value.Length < count;
                bool filled = i < value.Length;
                using (GraphicsPath path = Round(box, S(10)))
                {
                    using SolidBrush fill = new(active ? Palette.FieldHot : Palette.Field);
                    g.FillPath(fill, path);
                    Color border = error ? Palette.Red : active ? Palette.Cyan : filled ? Color.FromArgb(70, 110, 150) : Palette.Border;
                    using Pen pen = new(border, active || error ? 1.8F : 1F);
                    g.DrawPath(pen, path);
                }
                if (filled)
                    TextRenderer.DrawText(g, value[i].ToString(), digit, box, Palette.Ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                else if (active && caretOn)
                {
                    using Pen bar = new(Palette.Cyan, S(2));
                    int cx = box.X + box.Width / 2;
                    g.DrawLine(bar, cx, box.Y + box.Height / 4, cx, box.Bottom - box.Height / 4);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                caret.Dispose();
            base.Dispose(disposing);
        }
    }

    // Ana işlem düğmesi: elektrik mavisinden camgöbeğine; meşgulken açıklayıcı yazı gösterir.
    private sealed class PrimaryButton : Control
    {
        private bool hot;
        private bool pressed;
        private string? busy;

        public PrimaryButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Palette.Deep;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? Busy
        {
            get => busy;
            set { busy = value; Invalidate(); }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Text; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && Enabled)
                OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle box = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = Round(box, S(9));
            bool live = Enabled && busy == null;
            if (live)
            {
                Color start = hot ? ControlPaint.Light(Palette.Blue, 0.12F) : Palette.Blue;
                Color end = pressed ? ControlPaint.Dark(Palette.Teal, 0.1F) : Palette.Teal;
                using LinearGradientBrush fill = new(new Rectangle(0, 0, Width + 1, Height + 1), start, end, 0F);
                g.FillPath(fill, path);
                if (Focused)
                {
                    using Pen ring = new(Palette.Cyan, 1.6F);
                    g.DrawPath(ring, path);
                }
            }
            else
            {
                using SolidBrush fill = new(busy != null ? Color.FromArgb(24, 50, 88) : Palette.Field);
                g.FillPath(fill, path);
                using Pen pen = new(Palette.Border);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, busy ?? Text, AppFonts.Body(10F, FontStyle.Bold), box,
                live ? Color.White : busy != null ? Palette.Silver : Palette.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // Metin bağlantısı: "Değiştir", "Kodu yeniden gönder (1:58)", "Giriş ekranına dön".
    private sealed class LinkButton : Control
    {
        private bool hot;

        public LinkButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Palette.Deep;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.Link;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Centered { get; set; }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Busy { get; set; }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Text; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode is Keys.Space or Keys.Enter && Enabled)
                OnClick(EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled)
                base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Font font = AppFonts.Body(9F, hot && Enabled ? FontStyle.Underline | FontStyle.Bold : FontStyle.Bold);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                                    (Centered ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Right);
            if (!Centered && Text.StartsWith('←'))
                flags = (flags & ~TextFormatFlags.Right) | TextFormatFlags.Left;
            TextRenderer.DrawText(g, Text, font, ClientRectangle, Enabled ? Palette.Cyan : Palette.Dim, flags);
            if (Focused && Enabled)
            {
                using Pen dash = new(Color.FromArgb(120, Palette.Cyan)) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(dash, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    private enum BannerKind { None, Info, Success, Warning, Error }

    // Aşamanın altındaki bilgi/başarı/uyarı/hata kutusu; yüksekliği metne göre ayarlanır.
    private sealed class Banner : Control
    {
        private BannerKind kind;

        public Banner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Deep;
            Visible = false;
            AccessibleRole = AccessibleRole.Alert;
        }

        public BannerKind Kind => Visible ? kind : BannerKind.None;

        public void Show(BannerKind value, string message)
        {
            kind = value;
            Text = message;
            AccessibleName = message;
            int textWidth = Width - S(54);
            int height = TextRenderer.MeasureText(message, AppFonts.Body(9F), new Size(textWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            Height = Math.Max(S(42), height + S(20));
            Visible = true;
            Invalidate();
        }

        public new void Hide() => Visible = false;

        private Color Accent => kind switch
        {
            BannerKind.Success => Palette.Green,
            BannerKind.Warning => Palette.Amber,
            BannerKind.Error => Palette.Red,
            _ => Palette.Cyan
        };

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle box = new(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Round(box, S(8)))
            {
                using SolidBrush fill = new(Color.FromArgb(28, Accent));
                g.FillPath(fill, path);
                using Pen pen = new(Color.FromArgb(110, Accent));
                g.DrawPath(pen, path);
            }
            RectangleF dot = new(S(12), S(11), S(20), S(20));
            using (SolidBrush mark = new(Accent))
                g.FillEllipse(mark, dot);
            if (kind == BannerKind.Success)
                DrawCheck(g, RectangleF.Inflate(dot, -S(4), -S(4)), Palette.Deep, S(2));
            else
                TextRenderer.DrawText(g, kind == BannerKind.Info ? "i" : "!", AppFonts.Body(9.5F, FontStyle.Bold),
                    Rectangle.Round(dot), Palette.Deep, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Text, AppFonts.Body(9F), new Rectangle(S(42), S(10), Width - S(54), Height - S(20)),
                Palette.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }
    }

    // Parola gücü: dört bölümlü çubuk ve etiket (Zayıf / Orta / İyi / Güçlü).
    private sealed class StrengthMeter : Control
    {
        private int level;

        public StrengthMeter()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Deep;
            AccessibleName = "Parola gücü";
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int Level
        {
            get => level;
            set { level = value; AccessibleDescription = PasswordPolicy.StrengthText(value); Invalidate(); }
        }

        private Color Color => level switch
        {
            1 => Palette.Red,
            2 => Palette.Amber,
            3 => Palette.Green,
            _ => Palette.Cyan
        };

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int label = S(110), gap = S(6), height = S(6);
            int segment = (Width - label - gap * 3) / 4;
            for (int i = 0; i < 4; i++)
            {
                Rectangle bar = new(i * (segment + gap), (Height - height) / 2, segment, height);
                using GraphicsPath path = Round(bar, height / 2);
                using SolidBrush fill = new(i < level ? Color : Color.FromArgb(60, Palette.Border));
                g.FillPath(fill, path);
            }
            string text = level == 0 ? "Parola gücü" : $"Güç: {PasswordPolicy.StrengthText(level)}";
            TextRenderer.DrawText(g, text, AppFonts.Body(9F, FontStyle.Bold), new Rectangle(Width - label, 0, label, Height),
                level == 0 ? Palette.Dim : Color, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // Parola kuralları: karşılanan kural yeşil işaretli; geçersiz karakter kırmızı çarpılı.
    private sealed class RuleList : Control
    {
        private readonly List<(string Text, bool Met, bool Broken)> items = new();

        public RuleList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Deep;
            AccessibleName = "Parola kuralları";
        }

        public IReadOnlyList<(string Text, bool Met, bool Broken)> Items => items;

        // Dar iki sütuna sığan kısa adlar; tam metin PasswordPolicy'dedir ve hata mesajında görünür.
        private static string ShortText(PasswordPolicy.Requirement rule) => rule switch
        {
            PasswordPolicy.Requirement.Length => $"En az {PasswordPolicy.MinimumLength} karakter",
            PasswordPolicy.Requirement.Upper => "Büyük harf (A-Z)",
            PasswordPolicy.Requirement.Lower => "Küçük harf (a-z)",
            PasswordPolicy.Requirement.Digit => "Rakam (0-9)",
            PasswordPolicy.Requirement.Symbol => "Özel karakter (! @ # $ %)",
            _ => "Boşluk, Türkçe/Arapça yok"
        };

        public void Update(string password, string confirmation)
        {
            items.Clear();
            foreach (PasswordPolicy.RuleResult rule in PasswordPolicy.Evaluate(password))
            {
                bool broken = rule.Rule == PasswordPolicy.Requirement.Characters && password.Length > 0 && !rule.Met;
                items.Add((ShortText(rule.Rule), rule.Met, broken));
            }
            bool matches = password.Length > 0 && string.Equals(password, confirmation, StringComparison.Ordinal);
            items.Add(("Parolalar eşleşiyor", matches, confirmation.Length > 0 && !matches));
            AccessibleDescription = string.Join("; ", items.Select(i => $"{i.Text}: {(i.Met ? "tamam" : "eksik")}"));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int rows = (items.Count + 1) / 2, rowHeight = Height / Math.Max(1, rows), column = Width / 2;
            Font font = AppFonts.Body(8.5F);
            for (int i = 0; i < items.Count; i++)
            {
                (string text, bool met, bool broken) = items[i];
                int x = (i % 2) * column, y = (i / 2) * rowHeight;
                RectangleF dot = new(x, y + (rowHeight - S(14)) / 2F, S(14), S(14));
                Color color = met ? Palette.Green : broken ? Palette.Red : Palette.Dim;
                if (met)
                {
                    using SolidBrush fill = new(Palette.Green);
                    g.FillEllipse(fill, dot);
                    DrawCheck(g, RectangleF.Inflate(dot, -S(2), -S(2)), Palette.Deep, 1.8F);
                }
                else
                {
                    using Pen ring = new(color, 1.4F);
                    g.DrawEllipse(ring, dot);
                    if (broken)
                    {
                        using Pen cross = new(Palette.Red, 1.6F);
                        RectangleF inner = RectangleF.Inflate(dot, -S(4), -S(4));
                        g.DrawLine(cross, inner.Left, inner.Top, inner.Right, inner.Bottom);
                        g.DrawLine(cross, inner.Right, inner.Top, inner.Left, inner.Bottom);
                    }
                }
                TextRenderer.DrawText(g, text, font, new Rectangle(x + S(20), y, column - S(24), rowHeight),
                    met ? Palette.Silver : broken ? Palette.Red : Palette.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }

    // Başarı ekranındaki büyük işaret.
    private sealed class SuccessMark : Control
    {
        public SuccessMark()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Deep;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF outer = new(1, 1, Width - 3, Height - 3);
            using (SolidBrush halo = new(Color.FromArgb(36, Palette.Green)))
                g.FillEllipse(halo, outer);
            RectangleF inner = RectangleF.Inflate(outer, -S(12), -S(12));
            using (SolidBrush fill = new(Palette.Green))
                g.FillEllipse(fill, inner);
            DrawCheck(g, RectangleF.Inflate(inner, -S(10), -S(10)), Color.White, S(4));
        }
    }
}
