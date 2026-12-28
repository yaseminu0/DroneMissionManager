using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Security;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Forms;

// Giriş penceresi: alacakaranlıkta İHA hangarı zemininde ortalanmış buzlu cam kart.
// Açılınca veritabanı gerçekten denetlenir (eksik tablo varsa oluşturulur);
// bağlantı kurulmadan giriş düğmesi etkinleşmez. Teknik ayrıntı (sunucu, port) gösterilmez.
public sealed class LoginForm : XtraForm
{
    private const string SignInText = "Giriş Yap";
    private const string BusyText = "Giriş yapılıyor...";

    private readonly AuthenticationService authentication = new();
    private readonly Scene scene = new();
    private readonly Card card = new();
    private readonly InputField userField = new(AppIcons.User, "admin veya e-posta adresi", secret: false);
    private readonly InputField passField = new(AppIcons.Lock, "parolanız", secret: true);
    private readonly CheckToggle remember = new("Beni Hatırla");
    private readonly LinkText forgot = new("Şifremi Unuttum");
    private readonly Alert error = new(isError: true);
    private readonly GlowButton signIn = new();
    private readonly Alert notice = new(isError: false);
    private readonly System.Windows.Forms.Timer motion = new() { Interval = 15 };
    private readonly Stopwatch shakeClock = new();
    private int fadeDirection;          // 1: beliriyor, -1: kayboluyor
    private TaskCompletionSource? fadeDone;
    private int cardLeft;
    private int shakeOffset;
    private bool ready;
    private bool busy;
    private bool adminCreated;
    private string? initialPassword;

    // adminCreated: açılış ekranı ilk yönetici hesabını bu çalıştırmada oluşturduysa true.
    // initialPassword: o hesap için rastgele üretilen parola (ortam değişkeninden alındıysa null).
    public LoginForm(bool adminCreated = false, string? initialPassword = null)
    {
        this.adminCreated = adminCreated;
        this.initialPassword = initialPassword;
        Text = "DroneMissionManager — Giriş";
        StartPosition = FormStartPosition.CenterScreen;
        Size = UiKit.Scale(1200, 760);
        MinimumSize = UiKit.Scale(900, 700);
        IconOptions.SvgImage = AppIcons.Get(AppIcons.Drone);
        KeyPreview = true;
        BackColor = Palette.Deep;
        Opacity = 0;

        userField.Editor.TextChanged += (sender, e) => HideError();
        passField.Editor.TextChanged += (sender, e) => HideError();
        forgot.Click += (sender, e) =>
        {
            using ForgotPasswordDialog dialog = new(userField.Editor.Text);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                if (dialog.ResetEmail != null)
                    userField.Editor.Text = dialog.ResetEmail;
                passField.Editor.Text = "";
                ShowNotice("Parolanız güncellendi. Yeni parolanızla giriş yapın.");
                passField.Editor.Focus();
            }
        };
        signIn.Pressed += async (sender, e) => await SignInAsync();
        scene.Retry += async (sender, e) => await PrepareAsync();
        error.HeightChanged += (sender, e) => Arrange();
        notice.HeightChanged += (sender, e) => Arrange();
        motion.Tick += (sender, e) => Animate();

        string? remembered = UserPreferences.LoadUsername();
        userField.Editor.Text = remembered ?? "";
        remember.Checked = remembered != null;

        card.Controls.AddRange(new Control[] { userField, passField, remember, forgot, error, signIn, notice });
        scene.Controls.Add(card);
        scene.Dock = DockStyle.Fill;
        Controls.Add(scene);

        scene.Resize += (sender, e) => Arrange();
        Shown += async (sender, e) =>
        {
            StartFade(1);
            (userField.Editor.Text.Length == 0 ? userField.Editor : passField.Editor).Focus();
            await PrepareAsync();
        };
        Arrange();
        SetReady(false);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && !busy)
        {
            if (userField.Editor.Focused)
                passField.Editor.Focus();
            else
                _ = SignInAsync();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Veritabanı denetimi ve gerekiyorsa Kullanıcılar tablosunun kurulumu.
    private async Task PrepareAsync()
    {
        scene.ShowStatus(Scene.Link.Connecting, "Sunucuya bağlanılıyor...");
        SetReady(false);
        try
        {
            // İstisna arka plan görevinin içinde yakalanır; hata ayıklayıcı kodu durdurmaz.
            (bool created, string? generated, Exception? failure) = await Task.Run(() =>
            {
                try
                {
                    bool made = authentication.Prepare(out string? password);
                    return (made, password, (Exception?)null);
                }
                catch (Exception exception) { return (false, (string?)null, exception); }
            });
            if (IsDisposed)
                return;
            if (failure != null)
            {
                scene.ShowStatus(Scene.Link.Failed, "Sunucuya bağlanılamadı");
                ShowError(ErrorMessages.From(failure));
                return;
            }
            created |= adminCreated;
            generated ??= initialPassword;
            adminCreated = false;
            initialPassword = null;         // parola yalnızca bir kez gösterilir
            scene.ShowStatus(Scene.Link.Ready, "Sistem hazır");
            SetReady(true);
            if (created)
                ShowNotice(generated != null
                    ? "İlk yönetici hesabı oluşturuldu. Kullanıcı adı: admin · tek seferlik parola: " + generated +
                      " — bu parola yalnızca şimdi gösterilir; ilk girişte yeni parola belirlemeniz istenecek."
                    : "İlk yönetici hesabı oluşturuldu. Kullanıcı adı: admin · parola: " +
                      AuthenticationService.InitialPasswordVariable + " ortam değişkenindeki değer. İlk girişte yeni parola belirlemeniz istenecek.");
        }
        catch (Exception exception)
        {
            if (IsDisposed)
                return;
            scene.ShowStatus(Scene.Link.Failed, "Sunucuya bağlanılamadı");
            ShowError(ErrorMessages.From(exception));
        }
    }

    private async Task SignInAsync()
    {
        if (!ready || busy)
            return;
        busy = true;
        signIn.SetState(GlowButton.Mode.Busy);   // çift tıklama bu durumda yok sayılır
        HideError();
        string login = userField.Editor.Text, secret = passField.Editor.Text;
        try
        {
            SignInResult result = await Task.Run(() => authentication.TrySignIn(login, secret));
            if (IsDisposed)
                return;
            if (!result.Succeeded)
            {
                // Hatalı giriş: kart sallanır, kullanıcı adı korunur, yalnızca parola seçilir.
                Fail(result.Error ?? AuthenticationService.WrongCredentials);
                return;
            }
            UserPreferences.SaveUsername(remember.Checked ? Models.User.Normalize(login) : null);
            signIn.SetState(GlowButton.Mode.Success);
            await Task.Delay(700);
            await FadeOutAsync();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            if (!IsDisposed)
                Fail(ErrorMessages.From(exception));
        }
        finally
        {
            busy = false;
        }
    }

    private void Fail(string message)
    {
        signIn.SetState(GlowButton.Mode.Idle);
        ShowError(message);
        Shake();
        passField.Editor.Focus();
        passField.Editor.SelectAll();
    }

    private void SetReady(bool value)
    {
        ready = value;
        signIn.Enabled = value;
    }

    private void ShowError(string message) => error.Open(message);

    private void HideError() => error.Close();

    private void ShowNotice(string message) => notice.Open(message);

    // ---- Kart sallama ve pencere geçişleri -------------------------------------------

    private void Shake()
    {
        shakeClock.Restart();
        motion.Start();
    }

    private void StartFade(int direction)
    {
        fadeDirection = direction;
        motion.Start();
    }

    private Task FadeOutAsync()
    {
        fadeDone = new TaskCompletionSource();
        StartFade(-1);
        return fadeDone.Task;
    }

    private void Animate()
    {
        bool running = false;
        if (fadeDirection != 0)
        {
            Opacity = Math.Clamp(Opacity + fadeDirection * 0.09, 0, 1);
            if (Opacity is <= 0 or >= 1)
            {
                if (fadeDirection < 0)
                    fadeDone?.TrySetResult();
                fadeDirection = 0;
            }
            else
                running = true;
        }
        if (shakeClock.IsRunning)
        {
            // Sönümlü, hafif yatay salınım (~0,36 sn)
            double t = shakeClock.Elapsed.TotalSeconds, length = 0.36;
            int offset = 0;
            if (t < length)
            {
                offset = (int)(UiKit.Scale(5) * Math.Sin(t * Math.PI * 2 * 5.5) * (1 - t / length));
                running = true;
            }
            else
                shakeClock.Reset();
            shakeOffset = offset;
            card.Left = cardLeft + offset;
        }
        if (!running)
            motion.Stop();
    }

    // ---- Yerleşim --------------------------------------------------------------------

    // Kart pencerenin ortasındadır; içerik yüksekliğine göre boyu değişir.
    private void Arrange()
    {
        int s(int value) => UiKit.Scale(value);
        int width = Math.Min(s(400), Math.Max(s(320), scene.Width - s(40)));
        int x = s(32), inner = width - x * 2, y = s(28);
        int glow = InputField.Glow, pad = signIn.Pad;

        card.EmblemBox = new Rectangle((width - s(64)) / 2, y, s(64), s(64));
        y += s(64) + s(14);
        card.TitleTop = y;
        y += s(30);
        card.HeadingTop = y;
        y += s(20);
        card.TaglineTop = y;
        y += s(18) + s(12);
        card.DividerTop = y;
        y += s(16);
        card.InnerLeft = x;
        card.InnerWidth = inner;
        card.UserCaptionTop = y;
        y += s(20);
        userField.Bounds = new Rectangle(x - glow, y - glow, inner + glow * 2, s(44) + glow * 2);
        y += s(44) + s(14);
        card.PasswordCaptionTop = y;
        y += s(20);
        passField.Bounds = new Rectangle(x - glow, y - glow, inner + glow * 2, s(44) + glow * 2);
        y += s(44) + s(14);
        remember.Bounds = new Rectangle(x - s(2), y, inner / 2 + s(20), s(24));
        forgot.Bounds = new Rectangle(x + inner - forgot.PreferredWidth, y, forgot.PreferredWidth, s(24));
        y += s(24) + s(16);

        error.Width = inner;
        int errorHeight = error.CurrentHeight;
        error.Bounds = new Rectangle(x, y, inner, Math.Max(1, errorHeight));
        error.Visible = errorHeight > 0;
        if (errorHeight > 0)
            y += errorHeight + (int)(s(14) * Math.Min(1F, errorHeight / (float)Math.Max(1, error.FullHeight)));

        signIn.Bounds = new Rectangle(x - pad, y - pad, inner + pad * 2, s(48) + pad * 2);
        y += s(48) + s(16);

        notice.Width = inner;
        int noticeHeight = notice.CurrentHeight;
        notice.Bounds = new Rectangle(x, y, inner, Math.Max(1, noticeHeight));
        notice.Visible = noticeHeight > 0;
        if (noticeHeight > 0)
            y += noticeHeight + s(12);

        card.FooterTop = y;
        y += s(18) + s(22);
        int free = scene.Height - s(36);   // altta durum satırı
        cardLeft = (scene.Width - width) / 2;
        Rectangle anchor = new(cardLeft, Math.Max(s(16), (free - y) / 2), width, y);
        card.Home = anchor;
        card.Bounds = new Rectangle(anchor.X + shakeOffset, anchor.Y, anchor.Width, anchor.Height);
        scene.CardAnchor = anchor;
    }

    // ===================================================================================
    // Görsel bileşenler (yalnızca bu pencere kullanır)
    // ===================================================================================

    private static class Palette
    {
        public static readonly Color Deep = Color.FromArgb(7, 14, 27);
        public static readonly Color Glass = Color.FromArgb(10, 20, 38);
        public static readonly Color Field = Color.FromArgb(9, 17, 32);
        public static readonly Color Border = Color.FromArgb(44, 64, 92);
        public static readonly Color Cyan = Color.FromArgb(34, 211, 238);
        public static readonly Color CyanDeep = Color.FromArgb(6, 182, 212);
        public static readonly Color Royal = Color.FromArgb(29, 78, 216);
        public static readonly Color Blue = Color.FromArgb(59, 130, 246);
        public static readonly Color Green = Color.FromArgb(34, 197, 94);
        public static readonly Color GreenDeep = Color.FromArgb(22, 163, 74);
        public static readonly Color Ink = Color.FromArgb(244, 247, 251);
        public static readonly Color Silver = Color.FromArgb(190, 206, 222);
        public static readonly Color Muted = Color.FromArgb(148, 163, 184);
        public static readonly Color Dim = Color.FromArgb(110, 126, 148);
    }

    private static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0F, 1F);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    private static float EaseOut(float t) => 1 - MathF.Pow(1 - Math.Clamp(t, 0F, 1F), 3);

    // SVG simgeleri renk ve boyuta göre bir kez çizilip saklanır (renk geçişi 10 adımdır).
    private static readonly Dictionary<(string, int, int), Image> IconCache = new();

    private static Image Glyph(string name, Color color, int size)
    {
        var key = (name, color.ToArgb(), size);
        if (!IconCache.TryGetValue(key, out Image? image))
        {
            image = DevExpress.Utils.Svg.SvgBitmap.Create(AppIcons.Get(name, color))
                .Render(new Size(size, size), null, DevExpress.Utils.DefaultBoolean.True, DevExpress.Utils.DefaultBoolean.False);
            IconCache[key] = image;
        }
        return image;
    }

    private static Color Step10(Color a, Color b, float t) => Mix(a, b, MathF.Round(Math.Clamp(t, 0, 1) * 10) / 10);

    private static void DrawFaded(Graphics g, Image image, Rectangle target, float alpha)
    {
        if (alpha <= 0.01F)
            return;
        using ImageAttributes attributes = new();
        attributes.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Min(1F, alpha) });
        g.DrawImage(image, target, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
    }

    private static Bitmap? LoadImage(string name)
    {
        try
        {
            using MemoryStream stream = new(AppResources.Read(name));
            using Image image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            return null;
        }
    }

    // Harf aralıklı küçük başlık (ortalanmış).
    private static void DrawSpaced(Graphics g, string text, Font font, Color color, int centerX, int y, int spacing)
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int[] widths = text.Select(c => TextRenderer.MeasureText(g, c == ' ' ? "i" : c.ToString(), font, Size.Empty, flags).Width).ToArray();
        int total = widths.Sum() + spacing * (text.Length - 1);
        int x = centerX - total / 2;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != ' ')
                TextRenderer.DrawText(g, text[i].ToString(), font, new Point(x, y), color, flags);
            x += widths[i] + spacing;
        }
    }

    // Kendi zamanlayıcısıyla, yalnızca gerektiğinde canlanan denetim.
    // Kartın içindeyse zemin olarak kartın buzlu cam yüzeyini çizer.
    private abstract class Animated : Control
    {
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };

        protected Animated()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Glass;
            timer.Tick += (sender, e) =>
            {
                bool more = Step();
                Invalidate();
                if (!more)
                    timer.Stop();
            };
        }

        protected void Kick()
        {
            if (!IsDisposed && !timer.Enabled)
                timer.Start();
        }

        protected abstract bool Step();

        // Değeri hedefe yaklaştırır; hâlâ hareket ediyorsa true döner.
        protected static bool Approach(ref float value, float goal, float speed)
        {
            value += (goal - value) * speed;
            if (Math.Abs(goal - value) < 0.004F)
                value = goal;
            return value != goal;
        }

        protected Graphics Prepare(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (Parent is Card card)
                card.PaintSurface(g, Bounds);
            else
                g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            return g;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // ---- Zemin: hangar görseli, fareyi izleyen ışık, kartın arka parıltısı, durum satırı --
    private sealed class Scene : Animated
    {
        public enum Link { Connecting, Ready, Failed }

        private const string RetryText = "Yeniden dene";
        private readonly Bitmap? art = LoadImage("login-hangar.png");
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private Bitmap? cover, blurred, spot;
        private PointF light, lightGoal;
        private bool hovering;
        private Link link;
        private string status = "";
        private Rectangle retryBox;
        private bool overRetry;

        public event EventHandler? Retry;

        public Rectangle CardAnchor;

        public Scene()
        {
            BackColor = Palette.Deep;
        }

        // Kartın buzlu cam yüzeyi bu bulanık kopyadan alınır.
        public Bitmap? Blurred
        {
            get
            {
                Cover();
                return blurred;
            }
        }

        public Bitmap? Sharp => Cover();

        public void ShowStatus(Link value, string message)
        {
            link = value;
            status = message;
            Invalidate(new Rectangle(0, Height - UiKit.Scale(40), Width, UiKit.Scale(40)));
            Kick();
        }

        private PointF Rest => new(Width * 0.5F, Height * 0.55F);

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            cover?.Dispose();
            blurred?.Dispose();
            cover = blurred = null;
            if (!hovering)
                light = lightGoal = Rest;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            hovering = true;
            lightGoal = e.Location;
            bool over = link == Link.Failed && retryBox.Contains(e.Location);
            if (over != overRetry)
            {
                overRetry = over;
                Cursor = over ? Cursors.Hand : Cursors.Default;
            }
            Kick();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovering = false;
            lightGoal = Rest;
            Kick();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (link == Link.Failed && retryBox.Contains(e.Location))
                Retry?.Invoke(this, EventArgs.Empty);
        }

        protected override bool Step()
        {
            float lx = light.X, ly = light.Y;
            bool a = Approach(ref lx, lightGoal.X, 0.12F), b = Approach(ref ly, lightGoal.Y, 0.12F);
            light = new PointF(lx, ly);
            return a | b | link == Link.Connecting;
        }

        // Görsel pencereyi kaplayacak şekilde bir kez ölçeklenir; bulanık kopyası da o an hazırlanır.
        private Bitmap Cover()
        {
            if (cover != null)
                return cover;
            int w = Math.Max(1, Width), h = Math.Max(1, Height);
            cover = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(cover))
            {
                g.Clear(Palette.Deep);
                if (art != null)
                {
                    float scale = Math.Max(w / (float)art.Width, h / (float)art.Height);
                    float drawW = art.Width * scale, drawH = art.Height * scale;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(art, (w - drawW) / 2, (h - drawH) / 2, drawW, drawH);
                }
                // Kenarlarda hafif koyulaşma: kart öne çıkar.
                using GraphicsPath path = new();
                path.AddEllipse(-w / 4, -h / 4, w * 3 / 2, h * 3 / 2);
                using PathGradientBrush shade = new(path)
                {
                    CenterColor = Color.FromArgb(0, Palette.Deep),
                    SurroundColors = new[] { Color.FromArgb(150, 3, 7, 16) },
                    FocusScales = new PointF(0.5F, 0.5F)
                };
                g.FillRectangle(shade, 0, 0, w, h);
            }
            // Bulanıklık: küçültüp büyütmek (ucuz ve yumuşak)
            int f = Math.Max(8, UiKit.Scale(14));
            using Bitmap small = new(Math.Max(1, w / f), Math.Max(1, h / f));
            using (Graphics g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(cover, 0, 0, small.Width, small.Height);
            }
            blurred = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(blurred))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(small, new Rectangle(0, 0, w, h));
            }
            return cover;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            int s(int value) => UiKit.Scale(value);
            if (light.IsEmpty)
                light = lightGoal = Rest;
            g.DrawImageUnscaled(Cover(), 0, 0);

            // Fareyi izleyen yumuşak camgöbeği ışık (önceden çizilmiş görüntü)
            spot ??= Spot(s(280), 70);
            DrawFaded(g, spot, new Rectangle((int)light.X - spot.Width / 2, (int)light.Y - spot.Height / 2, spot.Width, spot.Height),
                hovering ? 1F : 0.45F);

            // Kartın arkasındaki yumuşak parıltı
            if (!CardAnchor.IsEmpty)
                for (int i = 6; i >= 1; i--)
                {
                    using GraphicsPath halo = Drawing.RoundedRectangle(Rectangle.Inflate(CardAnchor, i * 3, i * 3), s(16) + i * 3);
                    using Pen pen = new(Color.FromArgb(5 + (6 - i) * 4, 120, 200, 240), 3F);
                    g.DrawPath(pen, halo);
                }

            // Durum satırı: renkli nokta ve kısa cümle (teknik ayrıntı yok)
            Font font = AppFonts.Body(8.5F);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            Size size = TextRenderer.MeasureText(g, status, font, Size.Empty, flags);
            Size retry = link == Link.Failed ? TextRenderer.MeasureText(g, RetryText, AppFonts.Body(8.5F, FontStyle.Bold), Size.Empty, flags) : Size.Empty;
            int dot = s(8), total = dot + s(8) + size.Width + (retry.IsEmpty ? 0 : s(12) + retry.Width);
            int x = (Width - total) / 2, middle = Height - s(20);
            Color color = link switch
            {
                Link.Ready => Palette.Green,
                Link.Failed => Color.FromArgb(248, 113, 113),
                _ => Color.FromArgb(251, 191, 36)
            };
            if (link == Link.Connecting)
            {
                float pulse = 0.5F + 0.5F * MathF.Sin((float)clock.Elapsed.TotalSeconds * 5);
                int ring = dot + (int)(s(6) * pulse);
                using SolidBrush halo = new(Color.FromArgb((int)(70 * (1 - pulse)), color));
                g.FillEllipse(halo, x + dot / 2 - ring / 2, middle - ring / 2, ring, ring);
            }
            if (status.Length > 0)
            {
                using (SolidBrush brush = new(color))
                    g.FillEllipse(brush, x, middle - dot / 2, dot, dot);
                TextRenderer.DrawText(g, status, font, new Point(x + dot + s(8), middle - size.Height / 2), Palette.Silver, flags);
            }
            if (!retry.IsEmpty)
            {
                retryBox = new Rectangle(x + dot + s(8) + size.Width + s(12), middle - retry.Height / 2, retry.Width, retry.Height);
                TextRenderer.DrawText(g, RetryText, AppFonts.Body(8.5F, overRetry ? FontStyle.Bold | FontStyle.Underline : FontStyle.Bold),
                    retryBox.Location, Palette.Cyan, flags);
            }
        }

        private static Bitmap Spot(int radius, int alpha)
        {
            Bitmap image = new(radius * 2, radius * 2);
            using Graphics g = Graphics.FromImage(image);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = new();
            path.AddEllipse(0, 0, radius * 2, radius * 2);
            using PathGradientBrush brush = new(path)
            {
                CenterColor = Color.FromArgb(alpha, Palette.Cyan),
                SurroundColors = new[] { Color.FromArgb(0, Palette.Cyan) },
                Blend = new Blend { Factors = new[] { 0F, 0.25F, 0.65F, 1F }, Positions = new[] { 0F, 0.4F, 0.75F, 1F } }
            };
            g.FillEllipse(brush, 0, 0, radius * 2, radius * 2);
            return image;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                art?.Dispose();
                cover?.Dispose();
                blurred?.Dispose();
                spot?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ---- Buzlu cam kart: yüzeyi bir kez hazırlanır, alt denetimler de aynı yüzeyi kullanır --
    private sealed class Card : Control
    {
        public Rectangle Home;            // sallanmadan bağımsız konum (zemin buradan alınır)
        public Rectangle EmblemBox;
        public int TitleTop, HeadingTop, TaglineTop, DividerTop;
        public int InnerLeft, InnerWidth;
        public int UserCaptionTop, PasswordCaptionTop, FooterTop;
        private readonly Bitmap? emblem = LoadImage("drone-emblem.png");
        private Bitmap? surface;
        private Rectangle surfaceKey;

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
        }

        private Bitmap Surface()
        {
            if (surface != null && surfaceKey == Home && surface.Size == Size)
                return surface;
            surface?.Dispose();
            surfaceKey = Home;
            int w = Math.Max(1, Width), h = Math.Max(1, Height), s16 = UiKit.Scale(16);
            surface = new Bitmap(w, h);
            using Graphics g = Graphics.FromImage(surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Scene? scene = Parent as Scene;
            Rectangle source = new(Home.X, Home.Y, w, h);
            // Köşelerde keskin zemin, kartın içinde bulanık zemin + lacivert cam tonu
            if (scene?.Sharp is { } sharp)
                g.DrawImage(sharp, new Rectangle(0, 0, w, h), source, GraphicsUnit.Pixel);
            else
                g.Clear(Palette.Deep);
            using GraphicsPath path = Drawing.RoundedRectangle(new Rectangle(0, 0, w - 1, h - 1), s16);
            g.SetClip(path);
            if (scene?.Blurred is { } blur)
                g.DrawImage(blur, new Rectangle(0, 0, w, h), source, GraphicsUnit.Pixel);
            using (SolidBrush tint = new(Color.FromArgb(196, Palette.Glass)))
                g.FillRectangle(tint, 0, 0, w, h);
            using (LinearGradientBrush sheen = new(new Rectangle(0, 0, w, h / 2 + 1), Color.FromArgb(16, Color.White), Color.FromArgb(0, Color.White), 90F))
                g.FillRectangle(sheen, 0, 0, w, h / 2);
            g.ResetClip();
            using (LinearGradientBrush edge = new(new Rectangle(0, 0, w, h), Color.FromArgb(120, 170, 215, 240), Color.FromArgb(50, 120, 160, 200), 90F))
            using (Pen pen = new(edge, 1F))
                g.DrawPath(pen, path);
            return surface;
        }

        // Alt denetimin kapladığı bölgedeki cam yüzeyini çizer (kart koordinatlarında).
        public void PaintSurface(Graphics g, Rectangle child)
        {
            g.DrawImage(Surface(), new Rectangle(0, 0, child.Width, child.Height), child, GraphicsUnit.Pixel);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(Surface(), 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int s(int value) => UiKit.Scale(value);
            int center = Width / 2;

            // Amblem karosu
            if (!EmblemBox.IsEmpty)
            {
                for (int i = 3; i >= 1; i--)
                    using (GraphicsPath halo = Drawing.RoundedRectangle(Rectangle.Inflate(EmblemBox, i * 2, i * 2), s(16) + i * 2))
                    using (Pen pen = new(Color.FromArgb(12 * (4 - i), Palette.Cyan), 2F))
                        g.DrawPath(pen, halo);
                using (GraphicsPath box = Drawing.RoundedRectangle(EmblemBox, s(16)))
                using (LinearGradientBrush fill = new(EmblemBox, Color.FromArgb(30, 48, 74), Color.FromArgb(14, 26, 46), 90F))
                using (Pen pen = new(Color.FromArgb(120, 170, 215, 240), 1.2F))
                {
                    g.FillPath(fill, box);
                    g.DrawPath(pen, box);
                }
                if (emblem != null)
                {
                    int size = s(52);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(emblem, EmblemBox.X + (EmblemBox.Width - size) / 2, EmblemBox.Y + (EmblemBox.Height - size) / 2, size, size);
                }
            }

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            const TextFormatFlags centered = flags | TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g, "DroneMissionManager", AppFonts.Heading(17F), new Rectangle(0, TitleTop, Width, s(28)), Palette.Ink, centered);
            DrawSpaced(g, "SİSTEME GİRİŞ", AppFonts.Body(10.5F), Palette.Silver, center, HeadingTop, s(3));
            DrawSpaced(g, "İHA FİLO VE OPERASYON MERKEZİ", AppFonts.Body(7.5F), Palette.Muted, center, TaglineTop, s(1));

            // İnce ayraç
            Rectangle divider = new(InnerLeft, DividerTop, InnerWidth, 1);
            using (LinearGradientBrush line = new(new Rectangle(divider.X - 1, divider.Y, divider.Width + 2, 1), Color.Transparent, Color.Transparent, 0F)
                   {
                       InterpolationColors = new ColorBlend
                       {
                           Colors = new[] { Color.FromArgb(0, 150, 200, 235), Color.FromArgb(90, 150, 200, 235), Color.FromArgb(0, 150, 200, 235) },
                           Positions = new[] { 0F, 0.5F, 1F }
                       }
                   })
                g.FillRectangle(line, divider);

            Font caption = AppFonts.Body(9F);
            TextRenderer.DrawText(g, "Kullanıcı Adı veya E-posta", caption, new Point(InnerLeft, UserCaptionTop), Palette.Silver, flags);
            TextRenderer.DrawText(g, "Parola", caption, new Point(InnerLeft, PasswordCaptionTop), Palette.Silver, flags);

            // Alt bilgi: küçük kilit simgesi ve kısa cümle
            string footer = "Kurumsal İHA Operasyonları · Güvenli Erişim";
            Font small = AppFonts.Body(8.5F);
            Size size2 = TextRenderer.MeasureText(g, footer, small, Size.Empty, flags);
            int lockSize = s(12), x = center - (size2.Width + lockSize + s(6)) / 2;
            g.DrawImage(Glyph(AppIcons.Lock, Palette.Dim, lockSize), x, FooterTop + (size2.Height - lockSize) / 2, lockSize, lockSize);
            TextRenderer.DrawText(g, footer, small, new Point(x + lockSize + s(6), FooterTop), Palette.Dim, flags);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                emblem?.Dispose();
                surface?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ---- Giriş alanı: odakta camgöbeği kenar ve parıltı, simge rengi geçişi ---------
    private sealed class InputField : Animated
    {
        public static int Glow => UiKit.Scale(4);
        public readonly TextBox Editor = new() { BorderStyle = BorderStyle.None };
        private readonly string icon;
        private readonly bool secret;
        private float focus, eyeHover, eyeShown;
        private bool overEye;

        public InputField(string icon, string placeholder, bool secret)
        {
            this.icon = icon;
            this.secret = secret;
            Cursor = Cursors.IBeam;
            Editor.BackColor = Palette.Field;
            Editor.ForeColor = Palette.Ink;
            Editor.Font = AppFonts.Body(10.5F);
            Editor.PlaceholderText = placeholder;
            if (secret)
            {
                SetMasked(true);
                Editor.TextChanged += (sender, e) => SetMasked(!Revealed);
            }
            Editor.GotFocus += (sender, e) => Kick();
            Editor.LostFocus += (sender, e) => Kick();
            Controls.Add(Editor);
        }

        private const char Mask = '\u25CF';

        // Gizliyken noktalar biraz daha küçük yazı boyutuyla çizilir (sistemin iri noktalarından küçük).
        private void SetMasked(bool masked)
        {
            Editor.PasswordChar = masked ? Mask : '\0';
            // Boşken yer tutucu metin diğer alanla aynı boyda kalır.
            Font font = AppFonts.Body(masked && Editor.TextLength > 0 ? 8F : 10.5F);
            if (Editor.Font != font)
            {
                Editor.Font = font;
                PerformLayout();
            }
        }

        private bool Revealed => secret && Editor.PasswordChar == '\0';

        private Rectangle Box => new(Glow, Glow, Width - Glow * 2 - 1, Height - Glow * 2 - 1);

        private Rectangle EyeBox
        {
            get
            {
                int size = UiKit.Scale(32);
                return new Rectangle(Box.Right - size - UiKit.Scale(8), Box.Y + (Box.Height - size) / 2, size, size);
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int left = Glow + UiKit.Scale(46), right = Glow + (secret ? UiKit.Scale(48) : UiKit.Scale(16));
            int height = Editor.PreferredHeight;
            Editor.Bounds = new Rectangle(left, (Height - height) / 2, Math.Max(10, Width - left - right), height);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool over = secret && EyeBox.Contains(e.Location);
            if (over == overEye)
                return;
            overEye = over;
            Cursor = over ? Cursors.Hand : Cursors.IBeam;
            Kick();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            overEye = false;
            Kick();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (secret && EyeBox.Contains(e.Location))
            {
                // Parolayı göster / gizle; imleç metnin sonunda kalır.
                SetMasked(Revealed);
                Editor.Focus();
                Editor.SelectionStart = Editor.TextLength;
                Kick();
            }
            else
                Editor.Focus();
        }

        protected override bool Step()
        {
            bool a = Approach(ref focus, Editor.Focused ? 1 : 0, 0.18F);
            bool b = Approach(ref eyeHover, overEye ? 1 : 0, 0.2F);
            bool c = Approach(ref eyeShown, Revealed ? 1 : 0, 0.2F);
            return a | b | c;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            int radius = UiKit.Scale(10);
            Rectangle box = Box;
            // Odak parıltısı: kenarın dışında birkaç ince halka
            for (int i = Glow; i >= 1; i--)
            {
                int alpha = (int)(focus * 22 * (Glow - i + 1) / Glow);
                if (alpha <= 0)
                    continue;
                using GraphicsPath halo = Drawing.RoundedRectangle(Rectangle.Inflate(box, i, i), radius + i);
                using Pen pen = new(Color.FromArgb(alpha, Palette.Cyan), 1.5F);
                g.DrawPath(pen, halo);
            }
            using (GraphicsPath path = Drawing.RoundedRectangle(box, radius))
            using (SolidBrush fill = new(Palette.Field))
            using (Pen edge = new(Mix(Palette.Border, Palette.Cyan, focus), 1F + focus * 0.6F))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            int size = UiKit.Scale(18);
            g.DrawImage(Glyph(icon, Step10(Palette.Dim, Palette.Cyan, focus), size),
                box.X + UiKit.Scale(15), box.Y + (box.Height - size) / 2, size, size);

            if (!secret)
                return;
            Rectangle eye = EyeBox;
            if (eyeHover > 0.01F)
                using (SolidBrush hover = new(Color.FromArgb((int)(eyeHover * 36), Palette.Cyan)))
                    g.FillEllipse(hover, Rectangle.Inflate(eye, -2, -2));
            Color tint = Step10(Palette.Dim, Palette.Cyan, Math.Max(eyeHover, focus * 0.6F));
            // Göz simgesi yumuşakça çapraz geçişle değişir ve hafifçe büyüyüp küçülür.
            int iconSize = UiKit.Scale(18);
            float pulse = 1 + 0.12F * MathF.Sin(eyeShown * MathF.PI);
            int drawn = (int)(iconSize * pulse);
            Rectangle target = new(eye.X + (eye.Width - drawn) / 2, eye.Y + (eye.Height - drawn) / 2, drawn, drawn);
            DrawFaded(g, Glyph(AppIcons.Eye, tint, iconSize), target, 1 - eyeShown);
            DrawFaded(g, Glyph(AppIcons.EyeOff, tint, iconSize), target, eyeShown);
        }
    }

    // ---- Giriş düğmesi: üzerine gelince parlar; doğrulanırken döner, başarıda ✓ -------
    private sealed class GlowButton : Animated
    {
        public enum Mode { Idle, Busy, Success }

        private float hover, press, success, enabledLevel = 1, angle;
        private bool over, down;

        public event EventHandler? Pressed;

        public Mode State { get; private set; }

        public int Pad => UiKit.Scale(9);

        public GlowButton()
        {
            Cursor = Cursors.Hand;
        }

        public void SetState(Mode mode)
        {
            State = mode;
            Cursor = mode == Mode.Idle ? Cursors.Hand : Cursors.Default;
            Kick();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Kick();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Kick(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = down = false; Kick(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = e.Button == MouseButtons.Left; Kick(); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool click = down && ClientRectangle.Contains(e.Location);
            down = false;
            Kick();
            if (click && Enabled && State == Mode.Idle)
                Pressed?.Invoke(this, EventArgs.Empty);
        }

        protected override bool Step()
        {
            bool idle = State == Mode.Idle && Enabled;
            bool a = Approach(ref hover, over && idle ? 1 : 0, 0.16F);
            bool b = Approach(ref press, down && idle ? 1 : 0, 0.3F);
            bool c = Approach(ref success, State == Mode.Success ? 1 : 0, 0.1F);
            bool d = Approach(ref enabledLevel, Enabled ? 1 : 0, 0.2F);
            if (State == Mode.Busy)
            {
                angle = (angle + 9) % 360;
                return true;
            }
            return a | b | c | d;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            int s(int value) => UiKit.Scale(value);
            RectangleF area = new(Pad, Pad, Width - Pad * 2 - 1, Height - Pad * 2 - 1);
            float grow = hover * s(2) - press * s(2);
            area.Inflate(grow, grow * 0.5F);
            Rectangle body = Rectangle.Round(area);
            int radius = s(11);

            // Alttaki yumuşak ışık
            Color glowColor = Mix(Palette.Cyan, Palette.Green, success);
            float strength = (0.35F + 0.65F * Math.Max(hover, success)) * enabledLevel;
            for (int i = 4; i >= 1; i--)
            {
                using GraphicsPath halo = Drawing.RoundedRectangle(Rectangle.Inflate(body, i * 2, i * 2), radius + i * 2);
                using SolidBrush brush = new(Color.FromArgb((int)(strength * (8 + (4 - i) * 7)), glowColor));
                g.FillPath(brush, halo);
            }

            Color left = Mix(Mix(Palette.CyanDeep, Color.White, hover * 0.14F), Palette.Green, success);
            Color right = Mix(Mix(Palette.Royal, Color.White, hover * 0.14F), Palette.GreenDeep, success);
            Color gray = Color.FromArgb(51, 65, 85);
            left = Mix(gray, left, 0.3F + 0.7F * enabledLevel);
            right = Mix(gray, right, 0.3F + 0.7F * enabledLevel);
            using (GraphicsPath path = Drawing.RoundedRectangle(body, radius))
            using (LinearGradientBrush fill = new(new Rectangle(body.X - 1, body.Y, body.Width + 2, body.Height), left, right, 0F))
            {
                g.FillPath(fill, path);
                using Pen shine = new(Color.FromArgb(45, Color.White));
                g.DrawLine(shine, body.X + radius, body.Y + 1, body.Right - radius, body.Y + 1);
            }

            Font font = AppFonts.Body(11F, FontStyle.Bold);
            Color ink = Color.FromArgb((int)(140 + 115 * enabledLevel), Color.White);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            int middle = body.Y + body.Height / 2;
            switch (State)
            {
                case Mode.Busy:
                {
                    string text = BusyText;
                    Size size = TextRenderer.MeasureText(g, text, font, Size.Empty, flags);
                    int spin = s(16), x = body.X + (body.Width - size.Width - spin - s(10)) / 2;
                    Rectangle ring = new(x, middle - spin / 2, spin, spin);
                    using (Pen track = new(Color.FromArgb(70, Color.White), 2.2F))
                        g.DrawEllipse(track, ring);
                    using (Pen arc = new(Color.White, 2.2F) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(arc, ring, angle, 110);
                    TextRenderer.DrawText(g, text, font, new Point(x + spin + s(10), middle - size.Height / 2), ink, flags);
                    break;
                }
                case Mode.Success:
                {
                    string text = "Giriş başarılı";
                    Size size = TextRenderer.MeasureText(g, text, font, Size.Empty, flags);
                    int mark = s(18), x = body.X + (body.Width - size.Width - mark - s(10)) / 2;
                    DrawCheck(g, new Rectangle(x, middle - mark / 2, mark, mark), EaseOut(success * 1.3F));
                    TextRenderer.DrawText(g, text, font, new Point(x + mark + s(10), middle - size.Height / 2),
                        Color.FromArgb((int)(255 * Math.Min(1, success * 1.5F)), Color.White), flags);
                    break;
                }
                default:
                {
                    Size size = TextRenderer.MeasureText(g, SignInText, font, Size.Empty, flags);
                    // "Giriş Yap →": ok, üzerine gelince birkaç piksel ileri kayar.
                    int arrow = s(12), gap = s(10);
                    int x = body.X + (body.Width - size.Width - gap - arrow) / 2;
                    TextRenderer.DrawText(g, SignInText, font, new Point(x, middle - size.Height / 2), ink, flags);
                    float ax = x + size.Width + gap + hover * s(4), head = s(4);
                    using Pen pen = new(ink, 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLine(pen, ax, middle, ax + arrow, middle);
                    g.DrawLines(pen, new[] { new PointF(ax + arrow - head, middle - head), new PointF(ax + arrow, middle), new PointF(ax + arrow - head, middle + head) });
                    break;
                }
            }
        }

        // Onay işareti, ilerlemeye göre çizilir (0 → 1).
        private static void DrawCheck(Graphics g, Rectangle box, float progress)
        {
            using (SolidBrush circle = new(Color.FromArgb((int)(60 * progress), Color.White)))
                g.FillEllipse(circle, Rectangle.Inflate(box, UiKit.Scale(3), UiKit.Scale(3)));
            PointF a = new(box.X + box.Width * 0.18F, box.Y + box.Height * 0.52F);
            PointF b = new(box.X + box.Width * 0.42F, box.Y + box.Height * 0.76F);
            PointF c = new(box.X + box.Width * 0.84F, box.Y + box.Height * 0.26F);
            using Pen pen = new(Color.White, 2.6F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float first = Math.Min(1, progress / 0.4F), second = Math.Clamp((progress - 0.4F) / 0.6F, 0, 1);
            if (first > 0)
                g.DrawLine(pen, a, new PointF(a.X + (b.X - a.X) * first, a.Y + (b.Y - a.Y) * first));
            if (second > 0)
                g.DrawLine(pen, b, new PointF(b.X + (c.X - b.X) * second, b.Y + (c.Y - b.Y) * second));
        }
    }

    // ---- Satır içi uyarı: yukarıdan kayarak açılır -----------------------------------
    private sealed class Alert : Animated
    {
        private readonly bool isError;
        private string text = "";
        private float reveal;
        private bool open;

        public event EventHandler? HeightChanged;

        public int FullHeight { get; private set; }

        public int CurrentHeight => (int)(FullHeight * EaseOut(reveal));

        public string Message => open ? text : "";

        public Alert(bool isError)
        {
            this.isError = isError;
        }

        public void Open(string message)
        {
            text = message;
            open = true;
            Measure();
            Kick();
        }

        public void Close()
        {
            if (!open)
                return;
            open = false;
            Kick();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            int before = FullHeight;
            Measure();
            if (before != FullHeight)
                HeightChanged?.Invoke(this, EventArgs.Empty);
        }

        private Font Font9 => AppFonts.Body(9.5F);

        private int TextWidth => Math.Max(UiKit.Scale(80), Width - UiKit.Scale(58));

        private void Measure()
        {
            if (text.Length == 0)
            {
                FullHeight = 0;
                return;
            }
            int textHeight = TextRenderer.MeasureText(text, Font9, new Size(TextWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            FullHeight = Math.Max(UiKit.Scale(46), textHeight + UiKit.Scale(24));
        }

        protected override bool Step()
        {
            bool moving = Approach(ref reveal, open ? 1 : 0, 0.16F);
            HeightChanged?.Invoke(this, EventArgs.Empty);
            return moving;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            if (FullHeight <= 0 || reveal <= 0.001F)
                return;
            int s(int value) => UiKit.Scale(value);
            // İçerik yukarıdan aşağı kayar; görünen yükseklik kadar kırpılır.
            int offset = CurrentHeight - FullHeight;
            Rectangle box = new(0, offset, Width - 1, FullHeight - 1);
            float alpha = Math.Clamp(reveal * 1.4F, 0, 1);
            Color accent = isError ? Color.FromArgb(248, 113, 113) : Palette.Cyan;
            Color back = isError ? Color.FromArgb(54, 20, 32) : Color.FromArgb(10, 42, 62);
            Color ink = isError ? Color.FromArgb(254, 202, 202) : Color.FromArgb(207, 250, 254);
            using (GraphicsPath path = Drawing.RoundedRectangle(box, s(10)))
            using (SolidBrush fill = new(Color.FromArgb((int)(235 * alpha), back)))
            using (Pen edge = new(Color.FromArgb((int)(110 * alpha), accent)))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            using (SolidBrush bar = new(Color.FromArgb((int)(255 * alpha), accent)))
                g.FillRectangle(bar, box.X + 1, box.Y + s(10), s(3), box.Height - s(20));
            int icon = s(20);
            Rectangle dot = new(box.X + s(14), box.Y + s(12), icon, icon);
            using (SolidBrush brush = new(Color.FromArgb((int)(255 * alpha), accent)))
                g.FillEllipse(brush, dot);
            TextRenderer.DrawText(g, isError ? "!" : "i", AppFonts.Body(10F, FontStyle.Bold), dot,
                Color.FromArgb((int)(255 * alpha), Palette.Field), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, text, Font9, new Rectangle(box.X + s(44), box.Y + s(12), TextWidth, box.Height - s(16)),
                Color.FromArgb((int)(255 * alpha), ink), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    // ---- "Beni Hatırla" kutusu --------------------------------------------------------
    private sealed class CheckToggle : Animated
    {
        private readonly string caption;
        private float level, hover;
        private bool over, value;

        public CheckToggle(string caption)
        {
            this.caption = caption;
            Cursor = Cursors.Hand;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => value;
            set
            {
                this.value = value;
                Kick();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Kick(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Kick(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left)
                Checked = !Checked;
        }

        protected override bool Step()
        {
            bool a = Approach(ref level, value ? 1 : 0, 0.2F);
            bool b = Approach(ref hover, over ? 1 : 0, 0.2F);
            return a | b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            int s(int v) => UiKit.Scale(v);
            Rectangle box = new(s(2), (Height - s(17)) / 2, s(17), s(17));
            using (GraphicsPath path = Drawing.RoundedRectangle(box, s(5)))
            {
                using SolidBrush fill = new(Mix(Palette.Field, Palette.Cyan, level));
                using Pen edge = new(Mix(Mix(Palette.Border, Palette.Muted, hover * 0.6F), Palette.Cyan, level), 1.3F);
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            if (level > 0.05F)
            {
                using Pen mark = new(Color.FromArgb((int)(255 * level), Palette.Field), 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(mark, new[]
                {
                    new PointF(box.X + box.Width * 0.25F, box.Y + box.Height * 0.52F),
                    new PointF(box.X + box.Width * 0.43F, box.Y + box.Height * 0.70F),
                    new PointF(box.X + box.Width * 0.77F, box.Y + box.Height * 0.32F)
                });
            }
            TextRenderer.DrawText(g, caption, AppFonts.Body(9.5F), new Point(box.Right + s(9), (Height - s(17)) / 2),
                Mix(Palette.Muted, Palette.Ink, hover), TextFormatFlags.NoPadding);
        }
    }

    // ---- "Şifremi Unuttum" bağlantısı -------------------------------------------------
    private sealed class LinkText : Animated
    {
        private readonly string caption;
        private float hover;
        private bool over;

        public LinkText(string caption)
        {
            this.caption = caption;
            Cursor = Cursors.Hand;
        }

        public int PreferredWidth => TextRenderer.MeasureText(caption, AppFonts.Body(9.5F, FontStyle.Bold), Size.Empty, TextFormatFlags.NoPadding).Width + UiKit.Scale(4);

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Kick(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Kick(); }

        protected override bool Step() => Approach(ref hover, over ? 1 : 0, 0.2F);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Font font = AppFonts.Body(9.5F, FontStyle.Bold);
            Size size = TextRenderer.MeasureText(g, caption, font, Size.Empty, TextFormatFlags.NoPadding);
            int top = (Height - UiKit.Scale(17)) / 2;
            TextRenderer.DrawText(g, caption, font, new Point(Width - size.Width - UiKit.Scale(2), top),
                Mix(Palette.Cyan, Color.FromArgb(165, 243, 252), hover), TextFormatFlags.NoPadding);
            if (hover > 0.02F)
            {
                // Alt çizgi ortadan dışa doğru uzar.
                int line = (int)(size.Width * hover), x = Width - UiKit.Scale(2) - size.Width / 2 - line / 2;
                using Pen pen = new(Color.FromArgb((int)(200 * hover), Palette.Cyan));
                g.DrawLine(pen, x, top + size.Height + 1, x + line, top + size.Height + 1);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            motion.Dispose();
        base.Dispose(disposing);
    }
}
