using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Kontrol panelindeki görev renkleri: planlanan camgöbeği, süren yeşil, dikkat gerektiren
// (bitişi geçmiş veya İHA'sı bakımda) amber. Renk her zaman metin ve simgeyle birlikte kullanılır.
internal enum MissionTone { Planned, Active, Attention, Completed, Cancelled }

internal static class Dash
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static Color Planned => UiTheme.Cyan;
    public static Color Active => UiTheme.Green600;
    public static Color Attention => UiTheme.Amber600;
    public static Color Done => UiTheme.Blue600;
    public static Color Cancelled => UiTheme.Red600;

    public static Color ToneColor(MissionTone tone) => tone switch
    {
        MissionTone.Active => Active,
        MissionTone.Attention => Attention,
        MissionTone.Completed => Done,
        MissionTone.Cancelled => Cancelled,
        _ => Planned
    };

    public static string ToneText(MissionTone tone) => tone switch
    {
        MissionTone.Active => "Devam Ediyor",
        MissionTone.Attention => "Dikkat",
        MissionTone.Completed => "Tamamlandı",
        MissionTone.Cancelled => "İptal Edildi",
        _ => "Planlandı"
    };

    public static Color StatusColor(string status) => status switch
    {
        "In Progress" => Active,
        "Completed" => Done,
        "Cancelled" => Cancelled,
        _ => Planned
    };

    // Ekranda kısa durum adı; "Planlandı (Beklemede)" kartlara sığmaz.
    public static string StatusText(string status) => status switch
    {
        "Planned" => "Planlandı",
        _ => DisplayText.Translate(DisplayText.MissionStatuses, status)
    };

    public static MissionTone ToneOf(Mission mission, DateTime now)
    {
        if (mission.Status == "Completed")
            return MissionTone.Completed;
        if (mission.Status == "Cancelled")
            return MissionTone.Cancelled;
        if (AttentionReason(mission, now) != null)
            return MissionTone.Attention;
        return mission.Status == "In Progress" ? MissionTone.Active : MissionTone.Planned;
    }

    // Dikkat gerektiren açık görevin nedeni (kayıtlardan hesaplanır).
    public static string? AttentionReason(Mission mission, DateTime now)
    {
        if (!mission.IsOpen)
            return null;
        if (mission.Drone?.IsInMaintenance == true)
            return "Atanan İHA bakımda";
        return mission.PlannedEndDate < now ? "Planlanan bitiş zamanı geçti" : null;
    }

    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    public static Color Alpha(Color color, double alpha) =>
        Color.FromArgb(Math.Clamp((int)alpha, 0, 255), color.R, color.G, color.B);

    // Değeri hedefe yumuşakça yaklaştırır; hedefe varınca false döner.
    public static bool Approach(ref float value, float goal, float speed)
    {
        if (Math.Abs(goal - value) < 0.004F)
        {
            value = goal;
            return false;
        }
        value += (goal - value) * speed;
        return true;
    }

    public static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        GraphicsPath path = new();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // Yalnızca üst köşeleri yuvarlak dikdörtgen (sütun grafiği).
    public static GraphicsPath TopRound(RectangleF r, float radius)
    {
        float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height * 2)));
        GraphicsPath path = new();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddLine(r.Right, r.Y + d / 2, r.Right, r.Bottom);
        path.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        path.CloseFigure();
        return path;
    }

    public const TextFormatFlags Line = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                                        TextFormatFlags.EndEllipsis;

    public static void Text(Graphics g, string text, Font font, Rectangle box, Color color, TextFormatFlags extra = 0) =>
        TextRenderer.DrawText(g, text, font, box, color, Line | extra);

    public static int Measure(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;

    public static string Upper(string text) => text.ToUpper(Turkish);

    public static string Percent(double value) => "%" + value.ToString("0.#", Turkish);

    public static string Date(DateTime value) => value.ToString("dd.MM.yyyy HH:mm", Turkish);

    private static readonly Dictionary<(string, int, int), Image> Glyphs = new();

    // SVG simgesi verilen renk ve boyutta (önbellekli).
    public static Image Glyph(string icon, Color color, int size)
    {
        var key = (icon, color.ToArgb(), size);
        if (Glyphs.TryGetValue(key, out Image? image))
            return image;
        SvgImage svg = AppIcons.Get(icon, color);
        image = SvgBitmap.Create(svg).Render(new Size(size, size), null, DefaultBoolean.True, DefaultBoolean.False);
        if (Glyphs.Count > 400)
            Glyphs.Clear();
        Glyphs[key] = image;
        return image;
    }

    // Kartın dış ışığı: yuvarlak çerçevenin çevresine giderek silikleşen çizgiler.
    public static void Glow(Graphics g, RectangleF box, float radius, Color color, float strength, int rings = 5)
    {
        for (int i = rings; i >= 1; i--)
        {
            RectangleF r = RectangleF.Inflate(box, i * 1.4F, i * 1.4F);
            using GraphicsPath path = Round(r, radius + i * 1.4F);
            using Pen pen = new(Alpha(color, strength * 46 / (i + 0.6)), 1.6F);
            g.DrawPath(pen, path);
        }
    }
}

// Sürekli nabız (canlı nokta, işaret halkası) için ortak saat: her denetim kendi küçük
// alanını yeniler. Tek zamanlayıcı kullanıldığı için diğer zamanlayıcılar aksamaz.
internal static class PulseClock
{
    private static readonly System.Windows.Forms.Timer Timer = new() { Interval = 40 };
    private static event Action? Beat;

    static PulseClock() => Timer.Tick += (sender, e) => Beat?.Invoke();

    public static void Join(Action handler)
    {
        Beat += handler;
        Timer.Start();
    }

    public static void Leave(Action handler)
    {
        Beat -= handler;
        if (Beat == null)
            Timer.Stop();
    }

    // 0..1 arası dönen evre.
    public static float Phase(double seconds, double offset = 0)
    {
        double period = seconds * 1000;
        return (float)(((Environment.TickCount64 + offset * period) % period) / period);
    }
}

// Kendi çizilen denetimlerin tabanı: çift tamponlu, isteğe bağlı kısa animasyon saati
// ve ortak nabız saatine katılma.
internal abstract class DashControl : Control, IThemeAware
{
    private readonly System.Windows.Forms.Timer motion = new() { Interval = 15 };
    private readonly Action beat;
    private bool joined;

    protected DashControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        motion.Tick += (sender, e) =>
        {
            if (!Animate())
                motion.Stop();
            Invalidate();
        };
        beat = () =>
        {
            if (Visible && IsHandleCreated && Parent != null)
                OnPulse();
        };
    }

    protected ToolTipController Tips { get; } = new() { InitialDelay = 350, ReshowDelay = 100 };

    // Animasyon sürüyorsa true döner.
    protected virtual bool Animate() => false;

    // Nabız gerektiren denetim bu yöntemi doldurur ve UsesPulse true döner.
    protected virtual void OnPulse() { }
    protected virtual bool UsesPulse => false;

    protected void Kick()
    {
        if (IsHandleCreated && !IsDisposed && !motion.Enabled)
            motion.Start();
    }

    protected void ShowTip(string text)
    {
        if (text.Length == 0)
            Tips.HideHint();
        else
            Tips.ShowHint(text, ToolTipLocation.BottomRight, Cursor.Position);
    }

    public virtual void ApplyTheme(bool dark) => Invalidate();

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (UsesPulse && !joined)
        {
            PulseClock.Join(beat);
            joined = true;
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (joined)
        {
            PulseClock.Leave(beat);
            joined = false;
        }
        base.OnHandleDestroyed(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        Tips.HideHint();
        base.OnMouseLeave(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (joined)
            {
                PulseClock.Leave(beat);
                joined = false;
            }
            motion.Dispose();
            Tips.Dispose();
        }
        base.Dispose(disposing);
    }
}

// Kontrol panelinin kart kabuğu: simge, başlık, sağda not veya kaldırılabilir filtre etiketi.
// Vurgulandığında kenarı camgöbeği ışıkla parlar (gösterge kartına tıklanınca).
internal sealed class DashCard : Panel, IThemeAware
{
    public const int HeaderHeight = 42;
    private readonly string title;
    private readonly string icon;
    private readonly System.Windows.Forms.Timer motion = new() { Interval = 15 };
    private string note = "";
    private bool chip;
    private bool chipHot;
    private Rectangle chipBox;
    private bool highlighted;
    private float glow;
    private float flash;

    public DashCard(string title, string icon, Control? body = null, int padding = 12)
    {
        this.title = title;
        this.icon = icon;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        int pad = UiKit.Scale(padding);
        Padding = new Padding(pad, UiKit.Scale(HeaderHeight), pad, pad);
        Margin = new Padding(UiKit.Scale(6));
        Dock = DockStyle.Fill;
        BackColor = UiTheme.SurfaceDark;
        if (body != null)
        {
            body.Dock = DockStyle.Fill;
            Controls.Add(body);
        }
        motion.Tick += (sender, e) =>
        {
            bool moving = Dash.Approach(ref glow, highlighted ? 1 : 0, 0.14F);
            if (flash > 0)
            {
                flash = Math.Max(0, flash - 0.018F);
                moving = true;
            }
            if (!moving)
                motion.Stop();
            Invalidate();
        };
    }

    public event Action? ChipClosed;

    public string Title => title;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Note
    {
        get => note;
        set
        {
            note = value;
            chip = false;
            Invalidate();
        }
    }

    // Kaldırılabilir filtre etiketi (✕ ile kapanır); boş metin etiketi kaldırır.
    public void ShowChip(string text)
    {
        note = text;
        chip = text.Length > 0;
        Invalidate();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Highlighted
    {
        get => highlighted;
        set
        {
            if (highlighted == value)
                return;
            highlighted = value;
            motion.Start();
        }
    }

    // Kısa bir parlama: kullanıcının dikkatini bu karta çeker.
    public void Flash()
    {
        flash = 1;
        motion.Start();
    }

    public void ApplyTheme(bool dark)
    {
        BackColor = UiTheme.SurfaceDark;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.Workspace);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float radius = UiKit.Scale(14);
        float light = Math.Max(glow, flash);
        RectangleF box = new(0.5F, 0.5F, Width - 2, Height - 2);
        if (light > 0.01F)
            box = RectangleF.Inflate(box, -3, -3);

        using (GraphicsPath path = Dash.Round(box, radius))
        {
            using (SolidBrush fill = new(UiTheme.SurfaceDark))
                g.FillPath(fill, path);
            // Başlık bölgesinde ince bir ışık: kart zeminden bir kat yukarıda görünür.
            Rectangle top = new(0, 0, Width, UiKit.Scale(HeaderHeight));
            using (LinearGradientBrush sheen = new(top, Color.FromArgb(UiTheme.IsDark ? 14 : 0, Color.White),
                       Color.FromArgb(0, Color.White), 90F))
                g.FillPath(sheen, path);
            if (light > 0.01F)
                Dash.Glow(g, box, radius, UiTheme.Cyan, light, 3);
            using Pen edge = new(Dash.Mix(UiTheme.BorderDark, UiTheme.Cyan, light * 0.9), 1 + light);
            g.DrawPath(edge, path);
        }

        int pad = UiKit.Scale(16), header = UiKit.Scale(HeaderHeight);
        int glyph = UiKit.Scale(18);
        g.DrawImage(Dash.Glyph(icon, UiTheme.Cyan, glyph), pad, (header - glyph) / 2 + 1, glyph, glyph);
        Font titleFont = AppFonts.Heading(11.5F);
        int titleLeft = pad + glyph + UiKit.Scale(9);
        int titleWidth = Math.Min(Width - titleLeft - pad, Dash.Measure(title, titleFont) + 4);
        Dash.Text(g, title, titleFont, new Rectangle(titleLeft, 2, titleWidth, header), UiTheme.TextPrimaryDark);

        chipBox = Rectangle.Empty;
        if (note.Length == 0)
            return;
        int space = Width - titleLeft - titleWidth - pad - UiKit.Scale(12);
        if (!chip)
        {
            Font noteFont = AppFonts.Body(8.5F);
            if (space > UiKit.Scale(40))
                Dash.Text(g, note, noteFont, new Rectangle(Width - pad - space, 2, space, header),
                    UiTheme.TextSecondaryDark, TextFormatFlags.Right);
            return;
        }
        Font chipFont = AppFonts.Body(8F, FontStyle.Bold);
        int chipHeight = UiKit.Scale(24);
        int width = Math.Min(space, Dash.Measure(note, chipFont) + UiKit.Scale(40));
        if (width < UiKit.Scale(60))
            return;
        chipBox = new Rectangle(Width - pad - width, (header - chipHeight) / 2 + 1, width, chipHeight);
        using (GraphicsPath pill = Dash.Round(chipBox, chipHeight / 2F))
        using (SolidBrush fill = new(Dash.Mix(UiTheme.SurfaceDark, UiTheme.Cyan, chipHot ? 0.26 : 0.15)))
        using (Pen border = new(Dash.Alpha(UiTheme.Cyan, chipHot ? 200 : 120)))
        {
            g.FillPath(fill, pill);
            g.DrawPath(border, pill);
        }
        int cross = UiKit.Scale(22);
        Dash.Text(g, note, chipFont, new Rectangle(chipBox.X + UiKit.Scale(11), chipBox.Y, width - cross - UiKit.Scale(11), chipHeight),
            UiTheme.TextPrimaryDark);
        int cx = chipBox.Right - UiKit.Scale(14), cy = chipBox.Y + chipHeight / 2, arm = UiKit.Scale(3);
        using Pen x = new(UiTheme.Cyan, 1.6F);
        g.DrawLine(x, cx - arm, cy - arm, cx + arm, cy + arm);
        g.DrawLine(x, cx - arm, cy + arm, cx + arm, cy - arm);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool hot = chip && chipBox.Contains(e.Location);
        if (hot != chipHot)
        {
            chipHot = hot;
            Cursor = hot ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (chipHot)
        {
            chipHot = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (chip && chipBox.Contains(e.Location))
            ChipClosed?.Invoke();
        base.OnMouseClick(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            motion.Dispose();
        base.Dispose(disposing);
    }
}
