using System.Diagnostics;
using System.Drawing.Drawing2D;
using DroneMissionManager.Common;
using DroneMissionManager.Security;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Forms;

// Açılış ekranı: giriş ekranından önce gerçek denetimler yapılır.
//   1) PostgreSQL bağlantısı  2) veritabanı şeması (eksik migration uygulanır)  3) Ollama modeli
// Bir denetim başarısız olsa da uygulama açılır; giriş ekranı bağlantıyı yeniden dener.
public sealed class StartupForm : Form
{
    private enum StepState { Waiting, Running, Done, Failed }

    private sealed class Step
    {
        public required string Title { get; init; }
        public StepState State { get; set; }
        public string Detail { get; set; } = "bekliyor";
    }

    private readonly Step[] steps =
    {
        new() { Title = "Veritabanı bağlantısı · PostgreSQL" },
        new() { Title = "Veritabanı şeması ve hesaplar" },
        new() { Title = "Yapay zekâ servisi · Ollama" }
    };
    private readonly System.Windows.Forms.Timer spinner = new() { Interval = 40 };
    private readonly Bitmap? drone;
    private float angle;
    private float progress;

    // İlk yönetici hesabı bu açılışta oluşturulduysa giriş ekranı bunu bildirir.
    public bool AdminCreated { get; private set; }

    public StartupForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        Text = "DroneMissionManager";
        Size = UiKit.Scale(720, 430);
        DoubleBuffered = true;
        Icon = null;
        try
        {
            using MemoryStream stream = new(AppResources.Read("login-drone.png"));
            drone = new Bitmap(Image.FromStream(stream));
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }
        spinner.Tick += (sender, e) => { angle = (angle + 12) % 360; Invalidate(); };
        Shown += async (sender, e) => await RunAsync();
        Resize += (sender, e) => Region = new Region(Drawing.RoundedRectangle(new Rectangle(0, 0, Width, Height), UiKit.Scale(16)));
    }

    private async Task RunAsync()
    {
        spinner.Start();
        Stopwatch shown = Stopwatch.StartNew();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(12));

        // 1) Bağlantı ve 3) Ollama aynı anda denetlenir; şema adımı bağlantıyı bekler.
        Task<HealthResult> ollama = Measure(steps[2], () => new OllamaModelCheck().CheckAsync(timeout.Token));
        HealthResult database = await Measure(steps[0], () => new DatabaseHealthCheck().CheckAsync(timeout.Token));
        progress = 0.34F;

        if (database.IsHealthy)
        {
            steps[1].State = StepState.Running;
            steps[1].Detail = "denetleniyor...";
            Stopwatch watch = Stopwatch.StartNew();
            (bool created, Exception? failure) = await Task.Run(() =>
            {
                try { return (new AuthenticationService().Prepare(), (Exception?)null); }
                catch (Exception exception) { return (false, exception); }
            });
            AdminCreated = created;
            steps[1].State = failure == null ? StepState.Done : StepState.Failed;
            steps[1].Detail = failure == null
                ? (created ? "tablolar hazır · ilk yönetici oluşturuldu" : "tablolar güncel") + $" · {watch.ElapsedMilliseconds} ms"
                : ErrorMessages.From(failure);
        }
        else
        {
            steps[1].State = StepState.Failed;
            steps[1].Detail = "bağlantı olmadığı için atlandı";
        }
        progress = 0.67F;
        await ollama;
        progress = 1F;
        Invalidate();

        // Marka kısa süre görünsün; denetimler zaten uzun sürdüyse beklenmez.
        int rest = 900 - (int)shown.ElapsedMilliseconds;
        await Task.Delay(Math.Max(350, rest));
        spinner.Stop();
        DialogResult = DialogResult.OK;
        Close();
    }

    private async Task<HealthResult> Measure(Step step, Func<Task<HealthResult>> check)
    {
        step.State = StepState.Running;
        step.Detail = "denetleniyor...";
        Stopwatch watch = Stopwatch.StartNew();
        HealthResult result = await check();
        step.State = result.IsHealthy ? StepState.Done : StepState.Failed;
        step.Detail = result.IsHealthy ? $"{result.Message} · {watch.ElapsedMilliseconds} ms" : result.Message;
        Invalidate();
        return result;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        int s(int value) => UiKit.Scale(value);
        Rectangle all = ClientRectangle;

        // Lacivert zemin ve ince ızgara
        using (LinearGradientBrush back = new(all, Color.FromArgb(9, 20, 38), Color.FromArgb(14, 38, 66), 35F))
            g.FillRectangle(back, all);
        using (Pen grid = new(Color.FromArgb(14, 120, 200, 255)))
        {
            for (int x = 0; x < Width; x += s(32)) g.DrawLine(grid, x, 0, x, Height);
            for (int y = 0; y < Height; y += s(32)) g.DrawLine(grid, 0, y, Width, y);
        }
        if (drone != null)
        {
            int w = s(330), h = w * drone.Height / drone.Width;
            g.DrawImage(drone, new Rectangle(Width - w - s(6), s(26), w, h));
        }
        using (Pen edge = new(Color.FromArgb(60, 90, 140, 200)))
        using (GraphicsPath frame = Drawing.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), s(16)))
            g.DrawPath(edge, frame);

        // Marka
        Color white = Color.FromArgb(240, 246, 252), soft = Color.FromArgb(150, 172, 200), cyan = Color.FromArgb(34, 211, 238);
        using (Image logo = DevExpress.Utils.Svg.SvgBitmap.Create(AppIcons.Get(AppIcons.Drone))
                   .Render(new Size(s(40), s(40)), null, DevExpress.Utils.DefaultBoolean.True, DevExpress.Utils.DefaultBoolean.False))
            g.DrawImage(logo, s(36), s(36), s(40), s(40));
        TextRenderer.DrawText(g, "DroneMissionManager", AppFonts.Heading(20F), new Point(s(86), s(34)), white, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "İHA Filo ve Görev Yönetimi · Komuta Merkezi", AppFonts.Body(9.5F), new Point(s(88), s(68)), soft, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "SİSTEM BAŞLATILIYOR", AppFonts.Body(8F, FontStyle.Bold), new Point(s(38), s(140)), cyan, TextFormatFlags.NoPadding);

        // Denetim listesi
        int top = s(168);
        foreach (Step step in steps)
        {
            Rectangle mark = new(s(38), top + s(2), s(18), s(18));
            DrawMark(g, step.State, mark, cyan);
            TextRenderer.DrawText(g, step.Title, AppFonts.Body(10F, FontStyle.Bold), new Point(s(68), top), white, TextFormatFlags.NoPadding);
            Color detailColor = step.State == StepState.Failed ? Color.FromArgb(248, 140, 120) : soft;
            TextRenderer.DrawText(g, step.Detail, AppFonts.Body(8.5F), new Rectangle(s(68), top + s(21), s(420), s(18)), detailColor,
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            top += s(52);
        }

        // İlerleme çizgisi ve sürüm
        Rectangle track = new(s(38), Height - s(46), Width - s(76), s(3));
        using (SolidBrush rail = new(Color.FromArgb(40, 255, 255, 255)))
            g.FillRectangle(rail, track);
        if (progress > 0)
            using (LinearGradientBrush fill = new(track, Color.FromArgb(37, 99, 235), cyan, 0F))
                g.FillRectangle(fill, track.X, track.Y, (int)(track.Width * progress), track.Height);
        TextRenderer.DrawText(g, $"Sürüm {Application.ProductVersion.Split('+')[0]} · .NET 10 · DevExpress 26.1",
            AppFonts.Body(8F), new Point(s(38), Height - s(32)), soft, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "Canlı telemetri bağlantısı yoktur; veriler kayıtlardan gelir.", AppFonts.Body(8F),
            new Rectangle(0, Height - s(32), Width - s(38), s(18)), soft, TextFormatFlags.Right | TextFormatFlags.NoPadding);
    }

    private void DrawMark(Graphics g, StepState state, Rectangle box, Color cyan)
    {
        switch (state)
        {
            case StepState.Running:
                using (Pen ring = new(Color.FromArgb(60, cyan), 2.2F)) g.DrawEllipse(ring, box);
                using (Pen arc = new(cyan, 2.2F) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, box, angle, 100);
                break;
            case StepState.Done:
            case StepState.Failed:
                Color color = state == StepState.Done ? Color.FromArgb(34, 197, 94) : Color.FromArgb(239, 68, 68);
                using (SolidBrush fill = new(color)) g.FillEllipse(fill, box);
                using (Pen mark = new(Color.White, 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (state == StepState.Done)
                        g.DrawLines(mark, new[] { new PointF(box.X + box.Width * 0.28F, box.Y + box.Height * 0.52F),
                            new PointF(box.X + box.Width * 0.45F, box.Y + box.Height * 0.68F),
                            new PointF(box.X + box.Width * 0.74F, box.Y + box.Height * 0.34F) });
                    else
                    {
                        float a = box.Width * 0.32F;
                        g.DrawLine(mark, box.X + a, box.Y + a, box.Right - a, box.Bottom - a);
                        g.DrawLine(mark, box.Right - a, box.Y + a, box.X + a, box.Bottom - a);
                    }
                }
                break;
            default:
                using (Pen idle = new(Color.FromArgb(70, 255, 255, 255), 1.6F)) g.DrawEllipse(idle, box);
                break;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            spinner.Dispose();
            drone?.Dispose();
        }
        base.Dispose(disposing);
    }
}
