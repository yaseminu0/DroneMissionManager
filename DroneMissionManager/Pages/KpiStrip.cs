using System.Drawing.Drawing2D;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DroneMissionManager.Forms;

namespace DroneMissionManager.Pages;

// Kontrol panelinin üst şeridi: yuvarlak köşeli gösterge kartları. Her kart bir değer,
// kısa açıklama ve (varsa) son haftaların eğilim çizgisini gösterir; tıklanınca ilgili
// sayfa açılır. Kartlar genişliğe göre bir veya iki satıra dizilir.
internal sealed class KpiStrip : Control, IThemeAware
{
    private const int Gap = 12;
    private const int MinimumCardWidth = 150;
    private readonly Action<string> navigate;
    private List<DashboardTile> tiles = new();
    private readonly List<Rectangle> bounds = new();
    private int hot = -1;

    public KpiStrip(Action<string> navigate)
    {
        this.navigate = navigate;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    public int RequiredHeight { get; private set; } = UiKit.Scale(112);

    public void SetTiles(IEnumerable<DashboardTile> items)
    {
        tiles = items.ToList();
        Arrange(Width);
        Invalidate();
    }

    // Verilen genişliğe sığan satır sayısını hesaplar.
    public void Arrange(int width)
    {
        bounds.Clear();
        if (tiles.Count == 0 || width <= 0)
            return;
        int gap = UiKit.Scale(Gap);
        int perRow = Math.Clamp((width + gap) / (UiKit.Scale(MinimumCardWidth) + gap), 1, tiles.Count);
        int rows = (int)Math.Ceiling(tiles.Count / (double)perRow);
        perRow = (int)Math.Ceiling(tiles.Count / (double)rows);       // satırlar dengeli dolsun
        int height = UiKit.Scale(rows == 1 ? 112 : 96);
        int cardWidth = (width - gap * (perRow - 1)) / perRow;
        for (int i = 0; i < tiles.Count; i++)
            bounds.Add(new Rectangle((i % perRow) * (cardWidth + gap), (i / perRow) * (height + gap), cardWidth, height));
        RequiredHeight = rows * height + (rows - 1) * gap + 2;
    }

    public void ApplyTheme(bool dark) => Invalidate();

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange(Width);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = bounds.FindIndex(r => r.Contains(e.Location));
        if (index != hot)
        {
            hot = index;
            Cursor = index >= 0 && tiles[index].TargetPage.Length > 0 ? Cursors.Hand : Cursors.Default;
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
        int index = bounds.FindIndex(r => r.Contains(e.Location));
        if (index >= 0 && tiles[index].TargetPage.Length > 0)
            navigate(tiles[index].TargetPage);
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.Workspace);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        for (int i = 0; i < Math.Min(tiles.Count, bounds.Count); i++)
            DrawCard(g, tiles[i], bounds[i], i == hot && tiles[i].TargetPage.Length > 0);
    }

    private static void DrawCard(Graphics g, DashboardTile tile, Rectangle box, bool hot)
    {
        Rectangle frame = new(box.X, box.Y, box.Width - 1, box.Height - 1);
        using (GraphicsPath path = Drawing.RoundedRectangle(frame, UiKit.Scale(12)))
        {
            using SolidBrush fill = new(hot ? UiTheme.SurfaceDarkHover : UiTheme.SurfaceDark);
            using Pen edge = new(hot ? UiTheme.Cyan : UiTheme.BorderDark);
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
        }
        Color accent = tile.Accent == Color.Empty ? UiTheme.Cyan : tile.Accent;
        using (SolidBrush strip = new(accent))
            g.FillRectangle(strip, box.X + UiKit.Scale(14), box.Y, UiKit.Scale(36), 3);

        int pad = UiKit.Scale(14), icon = UiKit.Scale(34);
        bool compact = box.Height < UiKit.Scale(105);
        Rectangle badge = new(box.Right - pad - icon, box.Y + pad, icon, icon);
        using (GraphicsPath circle = Drawing.RoundedRectangle(badge, UiKit.Scale(10)))
        using (SolidBrush soft = new(Color.FromArgb(UiTheme.IsDark ? 40 : 28, accent)))
            g.FillPath(soft, circle);
        SvgImage svg = AppIcons.Get(tile.Icon, accent);
        int glyph = UiKit.Scale(20);
        using (Image image = SvgBitmap.Create(svg).Render(new Size(glyph, glyph), null, DefaultBoolean.True, DefaultBoolean.False))
            g.DrawImage(image, badge.X + (icon - glyph) / 2, badge.Y + (icon - glyph) / 2, glyph, glyph);

        // Başlık sığmazsa 7 puntoya kadar küçülür; o da yetmezse kısaltılır.
        int textWidth = badge.Left - box.X - pad - 4;
        string title = tile.Title.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        Font titleFont = AppFonts.Body(8F, FontStyle.Bold);
        for (float size = 7.5F; size >= 6.5F && TextRenderer.MeasureText(title, titleFont).Width > textWidth; size -= 0.5F)
            titleFont = AppFonts.Body(size, FontStyle.Bold);
        TextRenderer.DrawText(g, title, titleFont, new Rectangle(box.X + pad, box.Y + pad - 2, textWidth, UiKit.Scale(18)),
            UiTheme.TextSecondaryDark, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        // Değer simgenin altına taşmasın: sığmazsa yazı küçülür.
        Font valueFont = AppFonts.Heading(compact ? 17F : 21F);
        for (float size = (compact ? 17F : 21F) - 1F; size >= 12F &&
             TextRenderer.MeasureText(g, tile.Value, valueFont, Size.Empty, TextFormatFlags.NoPadding).Width > textWidth + 2; size -= 1F)
            valueFont = AppFonts.Heading(size);
        int valueTop = box.Y + pad + UiKit.Scale(17);
        TextRenderer.DrawText(g, tile.Value, valueFont, new Point(box.X + pad - 2, valueTop),
            UiTheme.TextPrimaryDark, TextFormatFlags.NoPadding);

        // Açıklama kartın tüm genişliğini kullanır; eğilim çizgisi değerin sağında, simgenin altındadır.
        int detailTop = box.Bottom - pad - UiKit.Scale(15);
        TextRenderer.DrawText(g, tile.Detail, AppFonts.Body(8.5F),
            new Rectangle(box.X + pad, detailTop, box.Width - pad * 2, UiKit.Scale(17)),
            UiTheme.TextSecondaryDark, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        if (tile.Trend.Count < 2)
            return;
        int valueRight = box.X + pad + TextRenderer.MeasureText(g, tile.Value, valueFont, Size.Empty, TextFormatFlags.NoPadding).Width;
        int left = Math.Max(valueRight + UiKit.Scale(10), box.Right - pad - UiKit.Scale(92));
        int top = badge.Bottom + UiKit.Scale(4), bottom = detailTop - UiKit.Scale(4);
        if (box.Right - pad - left >= UiKit.Scale(36) && bottom - top >= UiKit.Scale(12))
            DrawTrend(g, tile.Trend, Rectangle.FromLTRB(left, top, box.Right - pad, bottom), accent);
    }

    // Eğilim çizgisi: son haftaların değerleri, altı yarı saydam dolgulu.
    private static void DrawTrend(Graphics g, IReadOnlyList<double> values, Rectangle area, Color color)
    {
        double max = Math.Max(1, values.Max());
        PointF[] points = values.Select((value, i) => new PointF(
            area.X + area.Width * i / (float)(values.Count - 1),
            area.Bottom - (float)(value / max) * area.Height)).ToArray();
        using GraphicsPath fillPath = new();
        fillPath.AddLines(points);
        fillPath.AddLine(points[^1], new PointF(area.Right, area.Bottom));
        fillPath.AddLine(new PointF(area.Right, area.Bottom), new PointF(area.X, area.Bottom));
        using LinearGradientBrush shade = new(new Rectangle(area.X, area.Y - 1, area.Width, area.Height + 2),
            Color.FromArgb(70, color), Color.FromArgb(0, color), 90F);
        g.FillPath(shade, fillPath);
        using Pen line = new(color, 1.8F) { LineJoin = LineJoin.Round };
        g.DrawLines(line, points);
        using SolidBrush dot = new(color);
        g.FillEllipse(dot, points[^1].X - 3, points[^1].Y - 3, 6, 6);
    }
}

// Kontrol panelindeki tek gösterge kartı.
public sealed record DashboardTile(
    string Title, string Value, string Detail, string Icon, string TargetPage)
{
    // Haftalık değişim; geçmişi tutulmayan göstergelerde boştur.
    public IReadOnlyList<double> Trend { get; init; } = Array.Empty<double>();
    public Color Accent { get; init; } = Color.Empty;
}
