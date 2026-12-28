using System.Diagnostics;
using System.Drawing.Drawing2D;
using DroneMissionManager.Common;
using DroneMissionManager.Security;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Forms;

// Açılış ekranı: sade marka görünümü; arka planda gerçek denetimler yapılır.
//   1) PostgreSQL bağlantısı  2) veritabanı şeması (eksik migration uygulanır)  3) Ollama modeli
// Teknik ayrıntı gösterilmez; yalnızca kısa bir durum cümlesi yazar. Bir denetim başarısız olsa da
// giriş ekranı açılır ve bağlantıyı kendisi yeniden dener.
public sealed class StartupForm : Form
{
    private static readonly Color Deep = Color.FromArgb(6, 13, 27);
    private static readonly Color Cobalt = Color.FromArgb(26, 52, 90);
    private static readonly Color Cyan = Color.FromArgb(34, 211, 238);
    private static readonly Color Blue = Color.FromArgb(37, 99, 235);
    private static readonly Color Ink = Color.FromArgb(244, 247, 251);
    private static readonly Color Silver = Color.FromArgb(166, 196, 220);
    private static readonly Color Slate = Color.FromArgb(148, 163, 184);
    private static readonly Color Faint = Color.FromArgb(100, 118, 142);

    private readonly System.Windows.Forms.Timer frame = new() { Interval = 16 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Bitmap? emblem;
    private Bitmap? backdrop;
    private float target;        // denetimlerin gerçek ilerlemesi
    private float shown;         // ekrandaki çizgi; hedefe yumuşakça yaklaşır
    private string status = "Sistem hazırlanıyor...";
    private bool warning;
    private int fade = 1;        // 1: beliriyor, 0: sabit, -1: kayboluyor
    private TaskCompletionSource? faded;

    // İlk yönetici hesabı bu açılışta oluşturulduysa giriş ekranı bunu bildirir.
    public bool AdminCreated { get; private set; }

    // Rastgele üretilen ilk parola (yalnızca bellekte; giriş ekranında bir kez gösterilir).
    public string? InitialPassword { get; private set; }

    public StartupForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        Text = "DroneMissionManager";
        Size = UiKit.Scale(800, 450);
        DoubleBuffered = true;
        Opacity = 0;
        try
        {
            using MemoryStream stream = new(AppResources.Read("drone-emblem.png"));
            using Image source = Image.FromStream(stream);
            // Amblem bir kez ölçeklenir; her karede yeniden ölçeklenmez.
            int size = UiKit.Scale(150);
            emblem = new Bitmap(size, size);
            using Graphics g = Graphics.FromImage(emblem);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(0, 0, size, size));
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }
        frame.Tick += (sender, e) => Animate();
        Shown += async (sender, e) =>
        {
            frame.Start();
            await RunAsync();
        };
        Resize += (sender, e) =>
        {
            Region = new Region(Drawing.RoundedRectangle(new Rectangle(0, 0, Width, Height), UiKit.Scale(16)));
            backdrop?.Dispose();
            backdrop = null;
        };
    }

    private async Task RunAsync()
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(12));

        // Bağlantı ve yapay zekâ aynı anda denetlenir; şema adımı bağlantıyı bekler.
        Task<HealthResult> ai = new OllamaModelCheck().CheckAsync(timeout.Token);
        target = 0.18F;
        HealthResult database = await new DatabaseHealthCheck().CheckAsync(timeout.Token);
        target = 0.45F;

        if (database.IsHealthy)
        {
            (bool created, string? password, Exception? failure) = await Task.Run(() =>
            {
                try
                {
                    bool made = new AuthenticationService().Prepare(out string? generated);
                    return (made, generated, (Exception?)null);
                }
                catch (Exception exception) { return (false, (string?)null, exception); }
            });
            AdminCreated = created;
            InitialPassword = password;
            if (failure != null)
                Warn("Veriler hazırlanamadı; giriş ekranında yeniden denenecek.");
        }
        else
        {
            Warn("Sunucuya bağlanılamadı; giriş ekranında yeniden denenecek.");
        }
        target = 0.8F;
        await ai;   // sonucu Sistem İzleme sayfasında ayrıntılı görünür
        target = 1F;
        if (!warning)
            status = "Hazır";

        // Marka kısa süre görünsün; çizgi sonuna ulaşsın, sonra ekran kaybolarak girişe geçsin.
        int rest = (warning ? 1700 : 1300) - (int)elapsed.ElapsedMilliseconds;
        await Task.Delay(Math.Max(420, rest));
        await FadeOutAsync();
        frame.Stop();
        DialogResult = DialogResult.OK;
        Close();
    }

    private void Warn(string message)
    {
        warning = true;
        status = message;
    }

    private Task FadeOutAsync()
    {
        faded = new TaskCompletionSource();
        fade = -1;
        return faded.Task;
    }

    private void Animate()
    {
        if (fade == 1)
        {
            Opacity = Math.Min(1, Opacity + 0.07);
            if (Opacity >= 1)
                fade = 0;
        }
        else if (fade == -1)
        {
            Opacity = Math.Max(0, Opacity - 0.09);
            if (Opacity <= 0)
            {
                fade = 0;
                faded?.TrySetResult();
            }
        }
        // Çizgi gerçek ilerlemeye yumuşakça yaklaşır; hiçbir zaman onu geçmez.
        shown += (target - shown) * 0.06F;
        Invalidate();
    }

    // Zemin (katmanlı gradyan, yörünge yayları, eş yükselti çizgileri) bir kez çizilip saklanır.
    private Bitmap Backdrop()
    {
        if (backdrop != null)
            return backdrop;
        int s(int value) => UiKit.Scale(value);
        backdrop = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
        using Graphics g = Graphics.FromImage(backdrop);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle all = new(0, 0, Width, Height);
        g.Clear(Deep);
        // Ortası açık kobalt, kenarları koyu lacivert
        using (GraphicsPath path = new())
        {
            Rectangle light = new(-Width / 3, -Height / 2, Width * 5 / 3, Height * 2);
            path.AddEllipse(light);
            using PathGradientBrush brush = new(path)
            {
                CenterPoint = new PointF(Width / 2F, Height * 0.42F),
                CenterColor = Cobalt,
                SurroundColors = new[] { Deep },
                Blend = new Blend { Factors = new[] { 0F, 0.45F, 0.85F, 1F }, Positions = new[] { 0F, 0.4F, 0.75F, 1F } }
            };
            g.FillRectangle(brush, all);
        }
        // Yörünge yayları: sağ üst ve sol alt köşelerde iç içe halkalar, üzerinde küçük işaretler
        DrawOrbits(g, new Point(Width + s(30), -s(40)), s(110), 7, s(44), new[] { 2, 5 });
        DrawOrbits(g, new Point(-s(60), Height + s(40)), s(120), 6, s(46), new[] { 3 });
        // Eş yükselti çizgileri (dekoratif dalgalı kapalı eğriler)
        using (Pen contour = new(Color.FromArgb(16, 150, 200, 240), 1F))
        {
            for (int i = 0; i < 5; i++)
            {
                DrawContour(g, contour, new PointF(Width * 0.9F, Height * 0.16F), s(46 + i * 18), i);
                DrawContour(g, contour, new PointF(Width * 0.08F, Height * 0.86F), s(40 + i * 17), i + 3);
            }
        }
        using (Pen edge = new(Color.FromArgb(60, 120, 170, 220)))
        using (GraphicsPath border = Drawing.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), s(16)))
            g.DrawPath(edge, border);
        return backdrop;
    }

    private static void DrawOrbits(Graphics g, Point center, int first, int count, int step, int[] marked)
    {
        for (int i = 0; i < count; i++)
        {
            int r = first + i * step;
            using Pen pen = new(Color.FromArgb(Math.Max(10, 34 - i * 3), 150, 195, 235), 1F);
            g.DrawEllipse(pen, center.X - r, center.Y - r, r * 2, r * 2);
            if (Array.IndexOf(marked, i) < 0)
                continue;
            // Halkanın üzerinde küçük bir iz noktası
            double angle = (center.X > 0 ? 200 : 300 + i * 6) * Math.PI / 180;
            float x = center.X + (float)(Math.Cos(angle) * r), y = center.Y + (float)(Math.Sin(angle) * r);
            int dot = UiKit.Scale(5);
            using SolidBrush brush = new(Color.FromArgb(120, 150, 195, 235));
            g.FillEllipse(brush, x - dot / 2F, y - dot / 2F, dot, dot);
        }
    }

    private static void DrawContour(Graphics g, Pen pen, PointF center, int radius, int seed)
    {
        PointF[] points = new PointF[18];
        for (int i = 0; i < points.Length; i++)
        {
            double a = i * Math.PI * 2 / points.Length;
            double wobble = 1 + 0.12 * Math.Sin(a * 3 + seed) + 0.07 * Math.Cos(a * 5 + seed * 2);
            points[i] = new PointF(center.X + (float)(Math.Cos(a) * radius * 1.35 * wobble), center.Y + (float)(Math.Sin(a) * radius * wobble));
        }
        g.DrawClosedCurve(pen, points, 0.6F, FillMode.Alternate);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int s(int value) => UiKit.Scale(value);
        g.DrawImageUnscaled(Backdrop(), 0, 0);

        float t = (float)clock.Elapsed.TotalSeconds;
        float breath = 0.5F + 0.5F * MathF.Sin(t * 2.1F);   // nefes alan parıltı
        int centerX = Width / 2, emblemY = (int)(Height * 0.36F);

        // Amblemin arkasında yumuşak camgöbeği ışık
        int glow = s(115) + (int)(s(16) * breath);
        Rectangle halo = new(centerX - glow, emblemY - glow, glow * 2, glow * 2);
        using (GraphicsPath light = new())
        {
            light.AddEllipse(halo);
            using PathGradientBrush brush = new(light)
            {
                CenterColor = Color.FromArgb(60 + (int)(50 * breath), Cyan),
                SurroundColors = new[] { Color.FromArgb(0, Cyan) },
                Blend = new Blend { Factors = new[] { 0F, 0.18F, 0.55F, 1F }, Positions = new[] { 0F, 0.4F, 0.75F, 1F } }
            };
            g.FillEllipse(brush, halo);
        }
        if (emblem != null)
            g.DrawImageUnscaled(emblem, centerX - emblem.Width / 2, emblemY - emblem.Height / 2);

        // Marka
        Font title = AppFonts.Heading(26F);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        Size titleSize = TextRenderer.MeasureText(g, "DroneMissionManager", title, Size.Empty, flags);
        int titleY = (int)(Height * 0.545F);
        TextRenderer.DrawText(g, "DroneMissionManager", title, new Point(centerX - titleSize.Width / 2, titleY), Ink, flags);
        DrawSpaced(g, "İHA FİLO VE OPERASYON MERKEZİ", AppFonts.Body(10F), Silver, centerX, titleY + titleSize.Height + s(8), s(2));

        // İnce, parlayan ilerleme çizgisi
        int lineY = (int)(Height * 0.765F);
        Rectangle track = new(centerX - s(160), lineY, s(320), Math.Max(2, s(2)));
        using (SolidBrush rail = new(Color.FromArgb(38, 180, 210, 240)))
            g.FillRectangle(rail, track);
        Color accent = warning ? Color.FromArgb(251, 191, 36) : Cyan;
        int filled = Math.Max(s(8), (int)(track.Width * Math.Clamp(shown, 0, 1)));
        Rectangle bar = new(track.X, track.Y, filled, track.Height);
        using (LinearGradientBrush fill = new(new Rectangle(track.X - 1, track.Y, track.Width + 2, track.Height),
                   warning ? Color.FromArgb(217, 119, 6) : Blue, accent, 0F))
            g.FillRectangle(fill, bar);
        // Çizginin başında nabız gibi atan ışık
        float pulse = 0.5F + 0.5F * MathF.Sin(t * 5F);
        for (int i = 4; i >= 1; i--)
        {
            float r = s(2) * i * (0.85F + 0.3F * pulse);
            using SolidBrush head = new(Color.FromArgb(i == 1 ? 255 : (int)((24 + (4 - i) * 22) * (0.7F + 0.3F * pulse)), i == 1 ? Color.White : accent));
            g.FillEllipse(head, bar.Right - r, track.Y + track.Height / 2F - r, r * 2, r * 2);
        }
        // Dolu kısım üzerinde kayan parıltı
        float sweep = (t * 0.55F) % 1.5F - 0.25F;
        if (sweep > 0 && sweep < 1)
        {
            Rectangle shine = new(track.X + (int)(filled * sweep) - s(36), track.Y, s(72), track.Height);
            using LinearGradientBrush gloss = new(shine, Color.Transparent, Color.Transparent, 0F)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(0, Color.White), Color.FromArgb(190, Color.White), Color.FromArgb(0, Color.White) },
                    Positions = new[] { 0F, 0.5F, 1F }
                }
            };
            g.SetClip(bar);
            g.FillRectangle(gloss, shine);
            g.ResetClip();
        }

        // Kısa durum cümlesi
        TextRenderer.DrawText(g, status, AppFonts.Body(9.5F), new Rectangle(0, lineY + s(16), Width, s(20)),
            warning ? Color.FromArgb(252, 211, 77) : Slate, flags | TextFormatFlags.HorizontalCenter);

        // Alt bilgi
        string version = Application.ProductVersion.Split('+')[0];
        DrawSpaced(g, $"COMMERCIAL UAV FLEET & MISSION CONTROL SYSTEM  ·  SÜRÜM {version}", AppFonts.Body(7.5F), Faint,
            centerX, Height - s(34), s(1));
    }

    // Harf aralıklı küçük başlık (ortalanmış).
    private static void DrawSpaced(Graphics g, string text, Font font, Color color, int centerX, int y, int spacing)
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int[] widths = text.Select(c => c == ' ' ? TextRenderer.MeasureText(g, "i", font, Size.Empty, flags).Width
            : TextRenderer.MeasureText(g, c.ToString(), font, Size.Empty, flags).Width).ToArray();
        int total = widths.Sum() + spacing * (text.Length - 1);
        int x = centerX - total / 2;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != ' ')
                TextRenderer.DrawText(g, text[i].ToString(), font, new Point(x, y), color, flags);
            x += widths[i] + spacing;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            frame.Dispose();
            emblem?.Dispose();
            backdrop?.Dispose();
        }
        base.Dispose(disposing);
    }
}
