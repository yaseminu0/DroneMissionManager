using System.Drawing.Drawing2D;
using DroneMissionManager.Forms;

namespace DroneMissionManager.Pages;

internal enum KpiVisual { Trend, Segments, Ring }

// Gösterge kartı. Eğilim çizgisi yalnızca geçmişi kayıtlı değerlerde (haftalık görev ve
// uçuş süresi) çizilir; geçmişi olmayan değerlerde durum dağılımı veya oran gösterilir.
internal sealed record KpiCard(string Key, string Title, string Value, string Detail, Color Accent, string Page)
{
    public string Badge { get; init; } = "";
    public string Hint { get; init; } = "";
    public KpiVisual Visual { get; init; } = KpiVisual.Trend;
    public IReadOnlyList<double> Trend { get; init; } = Array.Empty<double>();
    public IReadOnlyList<(string Label, int Count, Color Color)> Segments { get; init; } = Array.Empty<(string, int, Color)>();
    public double Ratio { get; init; }
}

// Üst şerit: eşit genişlikte dört kart. Üzerine gelince kart hafifçe yükselir ve kenarı
// parlar; tıklayınca alttaki ilgili bölüm süzülür veya vurgulanır, çift tıklayınca sayfası açılır.
internal sealed class KpiDeck : DashControl
{
    private const int CardHeight = 104;
    private List<KpiCard> cards = new();
    private readonly List<Rectangle> slots = new();
    private float[] hover = Array.Empty<float>();
    private float[] chosen = Array.Empty<float>();
    private float grow;
    private int hot = -1;
    private int pressed = -1;

    public KpiDeck()
    {
        Cursor = Cursors.Hand;
    }

    public event Action<string?>? SelectionChanged;
    public event Action<string>? OpenRequested;

    public string? Selected { get; private set; }

    public int RequiredHeight { get; private set; } = UiKit.Scale(CardHeight + 10);

    protected override bool UsesPulse => true;

    public void SetCards(IEnumerable<KpiCard> items)
    {
        bool first = cards.Count == 0;
        cards = items.ToList();
        if (hover.Length != cards.Count)
        {
            hover = new float[cards.Count];
            chosen = cards.Select(c => c.Key == Selected ? 1F : 0F).ToArray();
        }
        if (first)
            grow = 0;
        Arrange(Width);
        Kick();
        Invalidate();
    }

    public void Select(string? key)
    {
        Selected = key;
        Kick();
    }

    public void Arrange(int width)
    {
        slots.Clear();
        if (cards.Count == 0 || width <= 0)
            return;
        int gap = UiKit.Scale(14), top = UiKit.Scale(4);
        int columns = width >= cards.Count * UiKit.Scale(205) + (cards.Count - 1) * gap ? cards.Count : 2;
        int rows = (int)Math.Ceiling(cards.Count / (double)columns);
        int height = UiKit.Scale(CardHeight);
        int cardWidth = (width - gap * (columns - 1)) / columns;
        for (int i = 0; i < cards.Count; i++)
            slots.Add(new Rectangle(i % columns * (cardWidth + gap), top + i / columns * (height + gap), cardWidth, height));
        RequiredHeight = top + rows * height + (rows - 1) * gap + UiKit.Scale(8);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange(Width);
    }

    protected override bool Animate()
    {
        bool moving = Dash.Approach(ref grow, 1, 0.08F);
        for (int i = 0; i < cards.Count && i < hover.Length; i++)
        {
            moving |= Dash.Approach(ref hover[i], i == hot ? 1 : 0, 0.2F);
            moving |= Dash.Approach(ref chosen[i], cards[i].Key == Selected ? 1 : 0, 0.18F);
        }
        return moving;
    }

    protected override void OnPulse()
    {
        for (int i = 0; i < Math.Min(slots.Count, cards.Count); i++)
            Invalidate(Visual(slots[i]));
    }

    private int HitTest(Point point) => slots.FindIndex(r => Rectangle.Inflate(r, 0, UiKit.Scale(4)).Contains(point));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = HitTest(e.Location);
        if (index != hot)
        {
            hot = index;
            Kick();
            ShowTip(index >= 0 ? cards[index].Hint : "");
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hot = pressed = -1;
        Kick();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressed = e.Button == MouseButtons.Left ? HitTest(e.Location) : -1;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        pressed = -1;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int index = HitTest(e.Location);
        if (index >= 0 && e.Button == MouseButtons.Left)
        {
            Selected = cards[index].Key == Selected ? null : cards[index].Key;
            Kick();
            SelectionChanged?.Invoke(Selected);
        }
        base.OnMouseClick(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        int index = HitTest(e.Location);
        if (index >= 0 && cards[index].Page.Length > 0)
            OpenRequested?.Invoke(cards[index].Page);
        base.OnMouseDoubleClick(e);
    }

    private static Rectangle Visual(Rectangle card)
    {
        int pad = UiKit.Scale(16);
        int left = card.X + (int)(card.Width * 0.52);
        return Rectangle.FromLTRB(left, card.Y + UiKit.Scale(34), card.Right - pad, card.Bottom - UiKit.Scale(32));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.Workspace);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < Math.Min(cards.Count, slots.Count); i++)
            DrawCard(g, cards[i], slots[i], hover[i], chosen[i], i == pressed);
    }

    private void DrawCard(Graphics g, KpiCard card, Rectangle slot, float h, float sel, bool down)
    {
        float lift = h * UiKit.Scale(3) - (down ? UiKit.Scale(1) : 0);
        RectangleF box = new(slot.X + 0.5F, slot.Y + 0.5F - lift, slot.Width - 1, slot.Height - 1);
        float radius = UiKit.Scale(14);
        if (box.Width < 20 || box.Height < 20)
            return;

        // Gölge: kart yükseldikçe belirginleşir.
        for (int i = 1; i <= 4; i++)
        {
            RectangleF shade = new(box.X + 2, box.Y + lift + i * 1.5F + 2, box.Width - 4, box.Height);
            using GraphicsPath path = Dash.Round(shade, radius);
            using SolidBrush brush = new(Color.FromArgb((int)((10 + 14 * h) / i), Color.Black));
            g.FillPath(brush, path);
        }

        Color accent = card.Accent;
        using (GraphicsPath path = Dash.Round(box, radius))
        {
            Color top = Dash.Mix(UiTheme.SurfaceDark, accent, 0.05 + 0.05 * h + 0.06 * sel);
            using (LinearGradientBrush fill = new(Rectangle.Round(box), top, UiTheme.SurfaceDark, 75F))
                g.FillPath(fill, path);
            // Sağ üstte yumuşak vurgu rengi ışığı.
            using (GraphicsPath corner = new())
            {
                RectangleF orb = new(box.Right - box.Width * 0.55F, box.Y - box.Height * 0.6F, box.Width * 0.9F, box.Height * 1.3F);
                corner.AddEllipse(orb);
                using PathGradientBrush light = new(corner)
                {
                    CenterColor = Dash.Alpha(accent, 26 + 30 * h),
                    SurroundColors = new[] { Dash.Alpha(accent, 0) }
                };
                Region old = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                g.FillPath(light, corner);
                g.Clip = old;
            }
            float glow = Math.Max(h * 0.75F, sel);
            if (glow > 0.01F)
                Dash.Glow(g, box, radius, sel > h ? UiTheme.Cyan : accent, glow, 4);
            using Pen edge = new(Dash.Mix(UiTheme.BorderDark, sel > 0.01F ? UiTheme.Cyan : accent, glow * 0.85), 1 + sel);
            g.DrawPath(edge, path);
        }

        Rectangle r = Rectangle.Round(box);
        int pad = UiKit.Scale(16);
        Font titleFont = AppFonts.Body(8.5F, FontStyle.Bold);
        string title = Dash.Upper(card.Title);

        // Sağ üstteki kısa eğilim etiketi.
        int badgeLeft = r.Right - pad;
        if (card.Badge.Length > 0)
        {
            Font badgeFont = AppFonts.Body(7.5F, FontStyle.Bold);
            int bh = UiKit.Scale(20), bw = Dash.Measure(card.Badge, badgeFont) + UiKit.Scale(16);
            Rectangle badge = new(r.Right - pad - bw, r.Y + pad - UiKit.Scale(3), bw, bh);
            using (GraphicsPath pill = Dash.Round(badge, UiKit.Scale(6)))
            using (SolidBrush fill = new(Dash.Alpha(accent, 34)))
            using (Pen border = new(Dash.Alpha(accent, 110)))
            {
                g.FillPath(fill, pill);
                g.DrawPath(border, pill);
            }
            Dash.Text(g, card.Badge, badgeFont, badge, Dash.Mix(accent, Color.White, UiTheme.IsDark ? 0.25 : 0),
                TextFormatFlags.HorizontalCenter);
            badgeLeft = badge.Left - UiKit.Scale(8);
        }
        Dash.Text(g, title, titleFont, new Rectangle(r.X + pad, r.Y + pad - UiKit.Scale(4), badgeLeft - r.X - pad, UiKit.Scale(20)),
            UiTheme.TextSecondaryDark);

        // Değer: karta göre küçülür, görselin altına taşmaz.
        Rectangle visual = Visual(Rectangle.Round(new RectangleF(slot.X, slot.Y - lift, slot.Width, slot.Height)));
        int valueWidth = visual.Left - r.X - pad - UiKit.Scale(6);
        float size = 25F;
        Font valueFont = AppFonts.Heading(size);
        while (size > 14F && Dash.Measure(card.Value, valueFont) > valueWidth)
            valueFont = AppFonts.Heading(size -= 1F);
        TextRenderer.DrawText(g, card.Value, valueFont, new Point(r.X + pad - UiKit.Scale(2), r.Y + UiKit.Scale(33)),
            UiTheme.TextPrimaryDark, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        Dash.Text(g, card.Detail, AppFonts.Body(8.5F), new Rectangle(r.X + pad, r.Bottom - pad - UiKit.Scale(12),
            r.Width - pad * 2, UiKit.Scale(18)), UiTheme.TextSecondaryDark);

        float shown = Dash.EaseOut(grow);
        switch (card.Visual)
        {
            case KpiVisual.Trend:
                DrawTrend(g, card.Trend, visual, accent, shown);
                break;
            case KpiVisual.Segments:
                DrawSegments(g, card.Segments, visual, shown);
                break;
            case KpiVisual.Ring:
                DrawRing(g, card.Ratio, visual, accent, shown);
                break;
        }
    }

    // Haftalık değerlerin yumuşak çizgisi; son noktada nabız atan nokta.
    private static void DrawTrend(Graphics g, IReadOnlyList<double> values, Rectangle area, Color color, float shown)
    {
        if (values.Count < 2 || area.Width < 30 || area.Height < 16)
            return;
        area = Rectangle.FromLTRB(area.X, area.Y + UiKit.Scale(6), area.Right - UiKit.Scale(6), area.Bottom - UiKit.Scale(6));
        double max = Math.Max(1, values.Max());
        PointF[] points = values.Select((value, i) => new PointF(
            area.X + area.Width * i / (float)(values.Count - 1),
            area.Bottom - (float)(value / max * area.Height * shown))).ToArray();

        using (GraphicsPath fill = new())
        {
            fill.AddCurve(points, 0.4F);
            fill.AddLine(points[^1], new PointF(area.Right, area.Bottom));
            fill.AddLine(new PointF(area.Right, area.Bottom), new PointF(area.X, area.Bottom));
            fill.CloseFigure();
            using LinearGradientBrush shade = new(new Rectangle(area.X, area.Y - 2, area.Width, area.Height + 4),
                Dash.Alpha(color, 70), Dash.Alpha(color, 0), 90F);
            g.FillPath(shade, fill);
        }
        using (Pen halo = new(Dash.Alpha(color, 45), UiKit.Scale(5)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawCurve(halo, points, 0.4F);
        using (Pen line = new(color, UiKit.Scale(2)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawCurve(line, points, 0.4F);

        PointF last = points[^1];
        float phase = PulseClock.Phase(1.8);
        float ring = UiKit.Scale(4) + phase * UiKit.Scale(7);
        using (SolidBrush wave = new(Dash.Alpha(color, 120 * (1 - phase))))
            g.FillEllipse(wave, last.X - ring, last.Y - ring, ring * 2, ring * 2);
        float dot = UiKit.Scale(4);
        using (SolidBrush core = new(color))
            g.FillEllipse(core, last.X - dot, last.Y - dot, dot * 2, dot * 2);
        float eye = dot * 0.45F;
        using (SolidBrush center = new(Color.White))
            g.FillEllipse(center, last.X - eye, last.Y - eye, eye * 2, eye * 2);
    }

    // Durum dağılımı: arada boşluk bırakılan parçalı çubuk ve sayılar.
    private static void DrawSegments(Graphics g, IReadOnlyList<(string Label, int Count, Color Color)> parts, Rectangle area, float shown)
    {
        int total = parts.Sum(p => p.Count);
        if (total == 0 || area.Width < 40)
            return;
        int barHeight = UiKit.Scale(8), gap = 2;
        Rectangle bar = new(area.X, area.Y + area.Height / 2 - barHeight, (int)(area.Width * shown), barHeight);
        var visible = parts.Where(p => p.Count > 0).ToList();
        float x = bar.X, usable = bar.Width - gap * (visible.Count - 1);
        using (GraphicsPath clip = Dash.Round(bar, barHeight / 2F))
        {
            Region old = g.Clip;
            g.SetClip(clip, CombineMode.Intersect);
            foreach (var part in visible)
            {
                float width = usable * part.Count / total;
                using SolidBrush brush = new(part.Color);
                g.FillRectangle(brush, x, bar.Y, width, bar.Height);
                x += width + gap;
            }
            g.Clip = old;
        }
        Font font = AppFonts.Body(8F, FontStyle.Bold);
        int left = area.X, top = bar.Bottom + UiKit.Scale(8), dot = UiKit.Scale(7);
        foreach (var part in visible)
        {
            string text = part.Count.ToString();
            int width = dot + UiKit.Scale(5) + Dash.Measure(text, font);
            if (left + width > area.Right)
                break;
            using (SolidBrush brush = new(part.Color))
                g.FillEllipse(brush, left, top + UiKit.Scale(5), dot, dot);
            Dash.Text(g, text, font, new Rectangle(left + dot + UiKit.Scale(5), top, width, UiKit.Scale(17)), UiTheme.TextPrimaryDark);
            left += width + UiKit.Scale(12);
        }
    }

    // Oran halkası; ucunda nabız atan nokta.
    private static void DrawRing(Graphics g, double ratio, Rectangle area, Color color, float shown)
    {
        int size = Math.Min(area.Height, UiKit.Scale(58));
        if (size < 24)
            return;
        float thick = UiKit.Scale(6);
        RectangleF ring = new(area.Right - size - UiKit.Scale(4) + thick / 2, area.Y + (area.Height - size) / 2F + thick / 2,
            size - thick, size - thick);
        using (Pen track = new(Dash.Alpha(UiTheme.BorderDark, 200), thick))
            g.DrawEllipse(track, ring);
        float sweep = (float)(Math.Clamp(ratio, 0, 1) * 360 * shown);
        if (sweep > 0.5F)
        {
            using (Pen halo = new(Dash.Alpha(color, 50), thick + UiKit.Scale(5)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(halo, ring, -90, sweep);
            using (Pen arc = new(color, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(arc, ring, -90, sweep);
            double angle = (-90 + sweep) * Math.PI / 180;
            PointF tip = new(ring.X + ring.Width / 2 + (float)Math.Cos(angle) * ring.Width / 2,
                ring.Y + ring.Height / 2 + (float)Math.Sin(angle) * ring.Height / 2);
            float phase = PulseClock.Phase(1.8, 0.3);
            float wave = thick * 0.6F + phase * UiKit.Scale(6);
            using SolidBrush pulse = new(Dash.Alpha(color, 110 * (1 - phase)));
            g.FillEllipse(pulse, tip.X - wave, tip.Y - wave, wave * 2, wave * 2);
        }
        Dash.Text(g, Dash.Percent(Math.Round(ratio * 100)), AppFonts.Body(8.5F, FontStyle.Bold), Rectangle.Round(ring),
            UiTheme.TextPrimaryDark, TextFormatFlags.HorizontalCenter);
    }
}

// Görev Durumları: dikey, renk geçişli sütunlar. Üzerine gelince sütun parlar ve kesin sayı
// ile yüzde gösterilir; tıklanınca Son Görevler tablosu o duruma göre süzülür.
internal sealed class StatusBars : DashControl
{
    private sealed record Bar(string Code, string Label, int Count, Color Color);
    private List<Bar> bars = new();
    private readonly List<Rectangle> hits = new();
    private float[] heat = Array.Empty<float>();
    private float grow;
    private int hot = -1;

    public event Action<string?>? StatusClicked;

    public string? Selected { get; private set; }

    public void SetCounts(IEnumerable<(string Code, string Label, int Count, Color Color)> items)
    {
        bool first = bars.Count == 0;
        bars = items.Select(i => new Bar(i.Code, i.Label, i.Count, i.Color)).ToList();
        if (heat.Length != bars.Count)
            heat = new float[bars.Count];
        if (first)
            grow = 0;
        Kick();
        Invalidate();
    }

    public void Select(string? code)
    {
        Selected = code;
        Kick();
    }

    protected override bool Animate()
    {
        bool moving = Dash.Approach(ref grow, 1, 0.07F);
        for (int i = 0; i < heat.Length; i++)
            moving |= Dash.Approach(ref heat[i], i == hot ? 1 : 0, 0.22F);
        return moving;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = hits.FindIndex(r => r.Contains(e.Location));
        if (index != hot)
        {
            hot = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            Kick();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hot = -1;
        Kick();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int index = hits.FindIndex(r => r.Contains(e.Location));
        if (index >= 0 && e.Button == MouseButtons.Left)
        {
            Selected = bars[index].Code == Selected ? null : bars[index].Code;
            Kick();
            StatusClicked?.Invoke(Selected);
        }
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.SurfaceDark);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        hits.Clear();
        if (bars.Count == 0)
            return;

        int labelHeight = UiKit.Scale(22), valueHeight = UiKit.Scale(20);
        Rectangle plot = Rectangle.FromLTRB(UiKit.Scale(4), valueHeight + UiKit.Scale(6), Width - UiKit.Scale(4), Height - labelHeight - UiKit.Scale(4));
        if (plot.Height < 12)
            return;
        using (Pen grid = new(Dash.Alpha(UiTheme.BorderDark, 120)) { DashStyle = DashStyle.Dot })
            for (int i = 0; i < 3; i++)
            {
                int y = plot.Y + plot.Height * i / 3;
                g.DrawLine(grid, plot.X, y, plot.Right, y);
            }
        using (Pen baseLine = new(UiTheme.BorderDark))
            g.DrawLine(baseLine, plot.X, plot.Bottom, plot.Right, plot.Bottom);

        int total = Math.Max(1, bars.Sum(b => b.Count));
        double max = Math.Max(1, bars.Max(b => b.Count));
        float slot = plot.Width / (float)bars.Count;
        float barWidth = Math.Min(slot * 0.5F, UiKit.Scale(58));
        float shown = Dash.EaseOut(grow);
        Rectangle? tipFor = null;
        int tipIndex = -1;
        for (int i = 0; i < bars.Count; i++)
        {
            Bar bar = bars[i];
            float h = heat[i];
            bool dim = (hot >= 0 && hot != i) || (Selected != null && Selected != bar.Code && hot < 0);
            float height = bar.Count == 0 ? UiKit.Scale(3) : Math.Max(UiKit.Scale(6), (float)(bar.Count / max * plot.Height * shown));
            float grown = h * UiKit.Scale(3);
            RectangleF rect = new(plot.X + slot * i + (slot - barWidth) / 2 - grown / 2, plot.Bottom - height, barWidth + grown, height);
            hits.Add(Rectangle.FromLTRB((int)(plot.X + slot * i), 0, (int)(plot.X + slot * (i + 1)), Height));
            int alpha = dim ? 110 : 255;
            if (bar.Count > 0)
            {
                if (h > 0.01F || Selected == bar.Code)
                    for (int ring = 4; ring >= 1; ring--)
                    {
                        RectangleF halo = RectangleF.Inflate(rect, ring * 1.5F, ring * 1.5F);
                        halo.Height -= ring * 1.5F;
                        using GraphicsPath glowPath = Dash.TopRound(halo, UiKit.Scale(7) + ring);
                        using Pen pen = new(Dash.Alpha(bar.Color, Math.Max(h, Selected == bar.Code ? 0.8F : 0) * 50 / ring), 1.5F);
                        g.DrawPath(pen, glowPath);
                    }
                using GraphicsPath path = Dash.TopRound(rect, UiKit.Scale(7));
                Color top = Dash.Mix(bar.Color, Color.White, 0.12 + 0.12 * h);
                Color bottom = Dash.Mix(bar.Color, UiTheme.SurfaceDark, 0.55);
                using LinearGradientBrush fill = new(Rectangle.Round(RectangleF.Inflate(rect, 0, 1)),
                    Dash.Alpha(top, alpha), Dash.Alpha(bottom, alpha), 90F);
                g.FillPath(fill, path);
                // Üstte ince parlak kenar.
                using Pen rim = new(Dash.Alpha(Color.White, (dim ? 30 : 70) + 60 * h), 1.2F);
                g.DrawLine(rim, rect.X + UiKit.Scale(6), rect.Y + 1, rect.Right - UiKit.Scale(6), rect.Y + 1);
                if (Selected == bar.Code)
                {
                    using Pen outline = new(UiTheme.Cyan, 1.6F);
                    g.DrawPath(outline, path);
                }
            }
            else
            {
                using SolidBrush stub = new(Dash.Alpha(bar.Color, 90));
                g.FillRectangle(stub, rect);
            }

            Color text = dim ? UiTheme.TextSecondaryDark : UiTheme.TextPrimaryDark;
            Dash.Text(g, bar.Count.ToString(), AppFonts.Heading(12F),
                new Rectangle((int)(plot.X + slot * i), (int)rect.Y - valueHeight - UiKit.Scale(2), (int)slot, valueHeight), text,
                TextFormatFlags.HorizontalCenter);
            Dash.Text(g, bar.Label, AppFonts.Body(8.5F),
                new Rectangle((int)(plot.X + slot * i), plot.Bottom + UiKit.Scale(4), (int)slot, labelHeight),
                Selected == bar.Code ? UiTheme.Cyan : UiTheme.TextSecondaryDark, TextFormatFlags.HorizontalCenter);
            if (i == hot)
            {
                tipFor = Rectangle.Round(rect);
                tipIndex = i;
            }
        }

        if (tipFor is Rectangle anchor && tipIndex >= 0)
        {
            Bar bar = bars[tipIndex];
            string head = bar.Label;
            string body = $"{bar.Count} görev ({Dash.Percent(100.0 * bar.Count / total)})";
            Font headFont = AppFonts.Body(8.5F, FontStyle.Bold), bodyFont = AppFonts.Body(8F);
            int width = Math.Max(Dash.Measure(head, headFont), Dash.Measure(body, bodyFont)) + UiKit.Scale(24);
            int height = UiKit.Scale(46);
            int x = Math.Clamp(anchor.X + anchor.Width / 2 + UiKit.Scale(10), 2, Width - width - 2);
            int y = Math.Clamp(anchor.Y + UiKit.Scale(4), 2, Height - height - 2);
            if (anchor.Right + width + UiKit.Scale(12) > Width)
                x = Math.Max(2, anchor.X - width - UiKit.Scale(8));
            Tooltip(g, new Rectangle(x, y, width, height), head, body, bar.Color);
        }
    }

    public static void Tooltip(Graphics g, Rectangle box, string head, string body, Color accent)
    {
        for (int i = 1; i <= 3; i++)
        {
            using GraphicsPath shade = Dash.Round(new RectangleF(box.X, box.Y + i * 1.5F, box.Width, box.Height), UiKit.Scale(8));
            using SolidBrush brush = new(Color.FromArgb(28 / i, Color.Black));
            g.FillPath(brush, shade);
        }
        using (GraphicsPath path = Dash.Round(box, UiKit.Scale(8)))
        using (SolidBrush fill = new(Dash.Alpha(Dash.Mix(UiTheme.SurfaceDarkElevated, UiTheme.Workspace, 0.4), 245)))
        using (Pen border = new(Dash.Alpha(accent, 150)))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        int pad = UiKit.Scale(12);
        Dash.Text(g, head, AppFonts.Body(8.5F, FontStyle.Bold), new Rectangle(box.X + pad, box.Y + UiKit.Scale(5), box.Width - pad * 2, UiKit.Scale(18)),
            UiTheme.TextPrimaryDark);
        Dash.Text(g, body, AppFonts.Body(8F), new Rectangle(box.X + pad, box.Y + UiKit.Scale(23), box.Width - pad * 2, UiKit.Scale(17)),
            UiTheme.TextSecondaryDark);
    }
}

// Filo Durumu: parlayan halka grafik. Ortada İHA sayısı ve görevdeki İHA; açıklamada
// bir duruma gelince halkanın o parçası kalınlaşır, diğerleri silikleşir.
internal sealed class FleetDonut : DashControl
{
    private sealed record Part(string Label, int Count, Color Color);
    private List<Part> parts = new();
    private readonly List<Rectangle> legend = new();
    private RectangleF ring;
    private float thickness;
    private float[] heat = Array.Empty<float>();
    private float grow;
    private int hot = -1;
    private string? highlight;
    private string subtitle = "";

    public void SetParts(IEnumerable<(string Label, int Count, Color Color)> items, string centerNote)
    {
        bool first = parts.Count == 0;
        parts = items.Select(i => new Part(i.Label, i.Count, i.Color)).ToList();
        subtitle = centerNote;
        if (heat.Length != parts.Count)
            heat = new float[parts.Count];
        if (first)
            grow = 0;
        Kick();
        Invalidate();
    }

    // Gösterge kartından gelen vurgu (ör. "Görevde").
    public void Highlight(string? label)
    {
        highlight = label;
        Kick();
    }

    private int FocusIndex => hot >= 0 ? hot : parts.FindIndex(p => p.Label == highlight);

    protected override bool Animate()
    {
        bool moving = Dash.Approach(ref grow, 1, 0.06F);
        int focus = FocusIndex;
        for (int i = 0; i < heat.Length; i++)
            moving |= Dash.Approach(ref heat[i], i == focus ? 1 : 0, 0.2F);
        return moving;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = legend.FindIndex(r => r.Contains(e.Location));
        if (index < 0 && parts.Count > 0)
            index = SegmentAt(e.Location);
        if (index != hot)
        {
            hot = index;
            Kick();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hot = -1;
        Kick();
        base.OnMouseLeave(e);
    }

    private int SegmentAt(Point point)
    {
        float cx = ring.X + ring.Width / 2, cy = ring.Y + ring.Height / 2;
        double distance = Math.Sqrt(Math.Pow(point.X - cx, 2) + Math.Pow(point.Y - cy, 2));
        if (Math.Abs(distance - ring.Width / 2) > thickness)
            return -1;
        double angle = (Math.Atan2(point.Y - cy, point.X - cx) * 180 / Math.PI + 90 + 360) % 360;
        int total = parts.Sum(p => p.Count);
        double start = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            double sweep = 360.0 * parts[i].Count / Math.Max(1, total);
            if (angle >= start && angle < start + sweep)
                return i;
            start += sweep;
        }
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.SurfaceDark);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        legend.Clear();
        int total = parts.Sum(p => p.Count);
        if (total == 0)
        {
            Dash.Text(g, "Henüz İHA kaydı yok", AppFonts.Body(9.5F), ClientRectangle, UiTheme.TextSecondaryDark,
                TextFormatFlags.HorizontalCenter);
            return;
        }

        int size = Math.Min(Height - UiKit.Scale(12), (int)(Width * 0.46));
        if (size < UiKit.Scale(46))
            return;
        thickness = Math.Max(UiKit.Scale(10), size * 0.12F);
        ring = new RectangleF(UiKit.Scale(10) + thickness / 2, (Height - size) / 2F + thickness / 2, size - thickness, size - thickness);
        float shown = Dash.EaseOut(grow);
        int focus = FocusIndex;
        float gap = parts.Count(p => p.Count > 0) > 1 ? 3F : 0F;
        float start = -90;
        using (Pen track = new(Dash.Alpha(UiTheme.BorderDark, 110), thickness))
            g.DrawEllipse(track, ring);
        for (int i = 0; i < parts.Count; i++)
        {
            Part part = parts[i];
            if (part.Count == 0)
                continue;
            float sweep = 360F * part.Count / total * shown;
            float h = i < heat.Length ? heat[i] : 0;
            bool dim = focus >= 0 && focus != i;
            float draw = Math.Max(0.5F, sweep - gap);
            float width = thickness + h * UiKit.Scale(5);
            using (Pen halo = new(Dash.Alpha(part.Color, (dim ? 14 : 38) + 40 * h), width + UiKit.Scale(7)))
                g.DrawArc(halo, ring, start + gap / 2, draw);
            using (Pen arc = new(Dash.Alpha(part.Color, dim ? 105 : 255), width))
                g.DrawArc(arc, ring, start + gap / 2, draw);
            start += sweep;
        }

        // Ortadaki özet; bir parça seçiliyse onun sayısı.
        string big = focus >= 0 ? $"{parts[focus].Count}" : $"{total} İHA";
        string small = focus >= 0 ? parts[focus].Label : subtitle;
        RectangleF inner = RectangleF.Inflate(ring, -thickness / 2 - 2, -thickness / 2 - 2);
        // Ortadaki yazı halkanın içine sığacak kadar küçülür.
        float bigSize = 16F;
        Font bigFont = AppFonts.Heading(bigSize);
        while (bigSize > 8F && Dash.Measure(big, bigFont) > inner.Width * 0.8F)
            bigFont = AppFonts.Heading(bigSize -= 1F);
        int bigHeight = (int)(bigFont.GetHeight(g) * 1.05F);
        Dash.Text(g, big, bigFont, new Rectangle((int)inner.X, (int)(inner.Y + inner.Height / 2 - bigHeight + 2), (int)inner.Width, bigHeight),
            UiTheme.TextPrimaryDark, TextFormatFlags.HorizontalCenter);
        Font smallFont = AppFonts.Body(inner.Width < UiKit.Scale(80) ? 7F : 8F);
        Dash.Text(g, small, smallFont, new Rectangle((int)inner.X + 2, (int)(inner.Y + inner.Height / 2 + 2), (int)inner.Width - 4, UiKit.Scale(16)),
            focus >= 0 ? parts[focus].Color : UiTheme.TextSecondaryDark, TextFormatFlags.HorizontalCenter);

        // Açıklama: sağda dikey liste.
        int left = (int)(ring.Right + thickness / 2 + UiKit.Scale(18));
        int rowHeight = UiKit.Scale(26);
        int rows = parts.Count;
        int top = Math.Max(UiKit.Scale(4), (Height - rows * rowHeight) / 2);
        Font font = AppFonts.Body(8.5F), countFont = AppFonts.Body(8.5F, FontStyle.Bold);
        for (int i = 0; i < parts.Count; i++)
        {
            Part part = parts[i];
            Rectangle row = new(left, top + i * rowHeight, Width - left - UiKit.Scale(8), rowHeight - 2);
            legend.Add(row);
            if (row.Width < UiKit.Scale(60))
                continue;
            float h = i < heat.Length ? heat[i] : 0;
            if (h > 0.01F)
            {
                using GraphicsPath back = Dash.Round(row, UiKit.Scale(6));
                using SolidBrush fill = new(Dash.Alpha(part.Color, 34 * h));
                g.FillPath(fill, back);
            }
            int dot = UiKit.Scale(9);
            using (SolidBrush brush = new(Dash.Alpha(part.Color, part.Count == 0 ? 90 : 255)))
                g.FillEllipse(brush, row.X + UiKit.Scale(8), row.Y + (row.Height - dot) / 2, dot, dot);
            Color text = part.Count == 0 ? UiTheme.TextSecondaryDark : UiTheme.TextPrimaryDark;
            Dash.Text(g, part.Label, font, new Rectangle(row.X + UiKit.Scale(24), row.Y, row.Width - UiKit.Scale(60), row.Height), text);
            Dash.Text(g, part.Count.ToString(), countFont, new Rectangle(row.Right - UiKit.Scale(40), row.Y, UiKit.Scale(32), row.Height),
                text, TextFormatFlags.Right);
        }
    }
}

// Son kayıtlar listesi: satıra gelince vurgulanır ve sağda "İncele" düğmesi çıkar.
// "Devam Ediyor" etiketindeki nokta nabız atar.
internal sealed record ListItem(int Id, string Primary, string Secondary, string Status, Color Color, string Symbol)
{
    public bool Live { get; init; }
    public string Tip { get; init; } = "";
}

internal sealed class RecentList : DashControl
{
    private List<ListItem> items = new();
    private string empty = "Henüz kayıt bulunmuyor";
    private string emptyIcon = AppIcons.Timeline;
    private int offset;
    private int hot = -1;
    private bool buttonHot;
    private Rectangle button;
    private float heat;

    public event Action<int>? Opened;

    protected override bool UsesPulse => true;

    private int RowHeight => UiKit.Scale(32);

    public void SetItems(IEnumerable<ListItem> rows, string emptyText, string icon)
    {
        items = rows.ToList();
        empty = emptyText;
        emptyIcon = icon;
        offset = Math.Clamp(offset, 0, MaxOffset);
        hot = -1;
        Invalidate();
    }

    private int MaxOffset => Math.Max(0, items.Count * RowHeight - Height);

    protected override void OnPulse()
    {
        for (int i = 0; i < items.Count; i++)
            if (items[i].Live)
                Invalidate(new Rectangle(0, i * RowHeight - offset, Width, RowHeight));
    }

    protected override bool Animate() => Dash.Approach(ref heat, hot >= 0 ? 1 : 0, 0.25F);

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int old = offset;
        offset = Math.Clamp(offset - Math.Sign(e.Delta) * RowHeight, 0, MaxOffset);
        if (offset != old)
        {
            if (e is HandledMouseEventArgs handled)
                handled.Handled = true;
            UpdateHot(e.Location);
            Invalidate();
        }
        base.OnMouseWheel(e);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        offset = Math.Clamp(offset, 0, MaxOffset);
    }

    private void UpdateHot(Point point)
    {
        int index = (point.Y + offset) / RowHeight;
        if (index < 0 || index >= items.Count || !ClientRectangle.Contains(point))
            index = -1;
        bool overButton = index >= 0 && button.Contains(point);
        if (index != hot)
        {
            hot = index;
            heat = 0;
            Kick();
            ShowTip(index >= 0 ? items[index].Tip : "");
        }
        if (overButton != buttonHot)
            buttonHot = overButton;
        Cursor = overButton ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        UpdateHot(e.Location);
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hot = -1;
        buttonHot = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (hot >= 0 && button.Contains(e.Location))
            Opened?.Invoke(items[hot].Id);
        base.OnMouseClick(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (hot >= 0)
            Opened?.Invoke(items[hot].Id);
        base.OnMouseDoubleClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.SurfaceDark);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        button = Rectangle.Empty;
        if (items.Count == 0)
        {
            EmptyState(g, ClientRectangle, empty, emptyIcon);
            return;
        }

        Font primaryFont = AppFonts.Body(9F, FontStyle.Bold), secondaryFont = AppFonts.Body(8.5F);
        Font badgeFont = AppFonts.Body(8F, FontStyle.Bold);
        int pad = UiKit.Scale(8), gap = UiKit.Scale(10);
        int badgeWidth = items.Max(i => Dash.Measure(i.Status, badgeFont)) + UiKit.Scale(30);
        int buttonWidth = Dash.Measure("İncele", AppFonts.Body(8F, FontStyle.Bold)) + UiKit.Scale(20);
        int available = Width - pad * 2 - badgeWidth - gap * 2;
        int secondaryWidth = Math.Min(items.Max(i => Dash.Measure(i.Secondary, secondaryFont)) + 4, (int)(available * 0.46));
        int primaryWidth = available - secondaryWidth;

        for (int i = 0; i < items.Count; i++)
        {
            Rectangle row = new(0, i * RowHeight - offset, Width - UiKit.Scale(4), RowHeight);
            if (row.Bottom < 0 || row.Y > Height)
                continue;
            ListItem item = items[i];
            if (i == hot)
            {
                using GraphicsPath back = Dash.Round(RectangleF.Inflate(row, 0, -2), UiKit.Scale(8));
                using SolidBrush fill = new(Dash.Alpha(Dash.Mix(UiTheme.SurfaceDarkHover, UiTheme.Cyan, 0.08), 120 + 135 * heat));
                g.FillPath(fill, back);
            }
            else if (i < items.Count - 1)
            {
                using Pen line = new(Dash.Alpha(UiTheme.BorderDark, 110));
                g.DrawLine(line, pad, row.Bottom - 1, row.Right - pad, row.Bottom - 1);
            }

            int x = row.X + pad;
            Dash.Text(g, item.Primary, primaryFont, new Rectangle(x, row.Y, primaryWidth, row.Height), UiTheme.TextPrimaryDark);
            x += primaryWidth + gap;
            Dash.Text(g, item.Secondary, secondaryFont, new Rectangle(x, row.Y, secondaryWidth, row.Height), UiTheme.TextSecondaryDark);

            // Satıra gelince etiket sola kayar, sağda İncele düğmesi görünür.
            int badgeRight = row.Right - pad;
            if (i == hot && row.Width > UiKit.Scale(260))
            {
                int bh = UiKit.Scale(24);
                button = new Rectangle(row.Right - pad - buttonWidth, row.Y + (row.Height - bh) / 2, buttonWidth, bh);
                using (GraphicsPath pill = Dash.Round(button, UiKit.Scale(6)))
                using (SolidBrush fill = new(buttonHot ? UiTheme.Cyan : Dash.Alpha(UiTheme.Cyan, 30 * heat)))
                using (Pen border = new(Dash.Alpha(UiTheme.Cyan, 200 * heat)))
                {
                    g.FillPath(fill, pill);
                    g.DrawPath(border, pill);
                }
                Dash.Text(g, "İncele", AppFonts.Body(8F, FontStyle.Bold), button,
                    buttonHot ? UiTheme.Workspace : Dash.Alpha(UiTheme.TextPrimaryDark, 255 * heat), TextFormatFlags.HorizontalCenter);
                badgeRight = button.Left - UiKit.Scale(8);
            }
            Badge(g, item, new Rectangle(badgeRight - badgeWidth, row.Y, badgeWidth, row.Height), badgeFont, i * 0.17);
        }

        // İnce kaydırma göstergesi.
        if (MaxOffset > 0)
        {
            int track = Height - 4, thumb = Math.Max(UiKit.Scale(24), track * Height / (items.Count * RowHeight));
            int y = 2 + (track - thumb) * offset / MaxOffset;
            using GraphicsPath bar = Dash.Round(new Rectangle(Width - UiKit.Scale(3), y, UiKit.Scale(3), thumb), 2);
            using SolidBrush brush = new(Dash.Alpha(UiTheme.TextSecondaryDark, 90));
            g.FillPath(brush, bar);
        }
    }

    // Durum etiketi sağa yaslanır; canlı durumda nokta nabız atar.
    private static void Badge(Graphics g, ListItem item, Rectangle cell, Font font, double seed)
    {
        int height = UiKit.Scale(22);
        int width = Math.Min(cell.Width, Dash.Measure(item.Status, font) + UiKit.Scale(30));
        Rectangle pill = new(cell.Right - width, cell.Y + (cell.Height - height) / 2, width, height);
        using (GraphicsPath path = Dash.Round(pill, height / 2F))
        using (SolidBrush fill = new(Dash.Alpha(item.Color, UiTheme.IsDark ? 32 : 26)))
        using (Pen border = new(Dash.Alpha(item.Color, 120)))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        int cx = pill.X + UiKit.Scale(12), cy = pill.Y + height / 2;
        if (item.Symbol.Length == 0)
        {
            float dot = UiKit.Scale(3);
            if (item.Live)
            {
                float phase = PulseClock.Phase(1.4, seed);
                float wave = dot + phase * UiKit.Scale(5);
                using SolidBrush ripple = new(Dash.Alpha(item.Color, 150 * (1 - phase)));
                g.FillEllipse(ripple, cx - wave, cy - wave, wave * 2, wave * 2);
            }
            using SolidBrush brush = new(item.Color);
            g.FillEllipse(brush, cx - dot, cy - dot, dot * 2, dot * 2);
        }
        else
            Dash.Text(g, item.Symbol, AppFonts.Installed(8F, FontStyle.Bold), new Rectangle(cx - UiKit.Scale(6), pill.Y, UiKit.Scale(12), height),
                item.Color, TextFormatFlags.HorizontalCenter);
        Color text = Dash.Mix(item.Color, UiTheme.TextPrimaryDark, UiTheme.IsDark ? 0.35 : 0.1);
        Dash.Text(g, item.Status, font, new Rectangle(pill.X + UiKit.Scale(21), pill.Y, pill.Width - UiKit.Scale(27), height), text);
    }

    public static void EmptyState(Graphics g, Rectangle area, string message, string icon)
    {
        int glyph = UiKit.Scale(30), circle = UiKit.Scale(56);
        int top = area.Y + (area.Height - circle - UiKit.Scale(30)) / 2;
        Rectangle back = new(area.X + (area.Width - circle) / 2, top, circle, circle);
        using (SolidBrush fill = new(Dash.Alpha(UiTheme.Cyan, 22)))
            g.FillEllipse(fill, back);
        using (Pen ring = new(Dash.Alpha(UiTheme.Cyan, 60)))
            g.DrawEllipse(ring, back);
        g.DrawImage(Dash.Glyph(icon, Dash.Alpha(UiTheme.Cyan, 230), glyph), back.X + (circle - glyph) / 2, back.Y + (circle - glyph) / 2, glyph, glyph);
        Dash.Text(g, message, AppFonts.Body(9.5F), new Rectangle(area.X, back.Bottom + UiKit.Scale(8), area.Width, UiKit.Scale(22)),
            UiTheme.TextSecondaryDark, TextFormatFlags.HorizontalCenter);
    }
}

// Olay zaman tüneli: kayıtlı uçuş günlükleri ile kalkış ve iniş zamanları. Noktalar ince
// bir çizgiyle bağlanır; yeşil kalkış/iniş/olumlu durum, camgöbeği bilgi, amber uyarı.
internal sealed record TimelineItem(DateTime When, string Text, Color Color, string Page, int Id)
{
    public string Tip { get; init; } = "";
}

internal sealed class EventTimeline : DashControl
{
    private List<TimelineItem> items = new();
    private int offset;
    private int hot = -1;

    public event Action<string, int>? Opened;

    protected override bool UsesPulse => true;

    private int RowHeight => UiKit.Scale(31);

    public void SetItems(IEnumerable<TimelineItem> rows)
    {
        items = rows.ToList();
        offset = Math.Clamp(offset, 0, MaxOffset);
        Invalidate();
    }

    private int MaxOffset => Math.Max(0, items.Count * RowHeight - Height);

    protected override void OnPulse()
    {
        if (items.Count > 0)
            Invalidate(new Rectangle(0, -offset, UiKit.Scale(30), RowHeight));
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int old = offset;
        offset = Math.Clamp(offset - Math.Sign(e.Delta) * RowHeight, 0, MaxOffset);
        if (offset != old)
        {
            if (e is HandledMouseEventArgs handled)
                handled.Handled = true;
            Invalidate();
        }
        base.OnMouseWheel(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = (e.Y + offset) / RowHeight;
        if (index < 0 || index >= items.Count)
            index = -1;
        if (index != hot)
        {
            hot = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            ShowTip(index >= 0 ? items[index].Tip : "");
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hot = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (hot >= 0 && e.Button == MouseButtons.Left)
            Opened?.Invoke(items[hot].Page, items[hot].Id);
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.SurfaceDark);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (items.Count == 0)
        {
            RecentList.EmptyState(g, ClientRectangle, "Henüz kayıt bulunmuyor", AppIcons.Timeline);
            return;
        }
        int rail = UiKit.Scale(14);
        Font timeFont = AppFonts.Body(8.5F), textFont = AppFonts.Body(9F);
        int timeWidth = Dash.Measure("00.00.0000 00:00", timeFont) + UiKit.Scale(4);
        using (Pen line = new(Dash.Alpha(UiTheme.BorderDark, 230), 1.5F))
        {
            int first = RowHeight / 2 - offset, last = (items.Count - 1) * RowHeight + RowHeight / 2 - offset;
            g.DrawLine(line, rail, first, rail, last);
        }
        for (int i = 0; i < items.Count; i++)
        {
            Rectangle row = new(0, i * RowHeight - offset, Width - UiKit.Scale(4), RowHeight);
            if (row.Bottom < 0 || row.Y > Height)
                continue;
            TimelineItem item = items[i];
            if (i == hot)
            {
                using GraphicsPath back = Dash.Round(new RectangleF(rail + UiKit.Scale(12), row.Y + 2, row.Width - rail - UiKit.Scale(12), row.Height - 4), UiKit.Scale(7));
                using SolidBrush fill = new(Dash.Mix(UiTheme.SurfaceDarkHover, UiTheme.Cyan, 0.06));
                g.FillPath(fill, back);
            }
            float cy = row.Y + row.Height / 2F, dot = UiKit.Scale(5);
            if (i == 0)
            {
                float phase = PulseClock.Phase(2.0);
                float wave = dot + phase * UiKit.Scale(7);
                using SolidBrush ripple = new(Dash.Alpha(item.Color, 130 * (1 - phase)));
                g.FillEllipse(ripple, rail - wave, cy - wave, wave * 2, wave * 2);
            }
            using (SolidBrush halo = new(Dash.Alpha(item.Color, 50)))
                g.FillEllipse(halo, rail - dot - 3, cy - dot - 3, (dot + 3) * 2, (dot + 3) * 2);
            using (SolidBrush core = new(item.Color))
                g.FillEllipse(core, rail - dot, cy - dot, dot * 2, dot * 2);
            using (Pen ring = new(UiTheme.SurfaceDark, 1.5F))
                g.DrawEllipse(ring, rail - dot, cy - dot, dot * 2, dot * 2);

            int x = rail + UiKit.Scale(20);
            Dash.Text(g, Dash.Date(item.When), timeFont, new Rectangle(x, row.Y, timeWidth, row.Height), UiTheme.TextSecondaryDark);
            x += timeWidth + UiKit.Scale(6);
            Dash.Text(g, "—  " + item.Text, textFont, new Rectangle(x, row.Y, row.Width - x - UiKit.Scale(6), row.Height), UiTheme.TextPrimaryDark);
        }
        if (MaxOffset > 0)
        {
            int track = Height - 4, thumb = Math.Max(UiKit.Scale(24), track * Height / (items.Count * RowHeight));
            int y = 2 + (track - thumb) * offset / MaxOffset;
            using GraphicsPath bar = Dash.Round(new Rectangle(Width - UiKit.Scale(3), y, UiKit.Scale(3), thumb), 2);
            using SolidBrush brush = new(Dash.Alpha(UiTheme.TextSecondaryDark, 90));
            g.FillPath(brush, bar);
        }
    }
}
