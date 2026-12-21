using DevExpress.Utils;
using DevExpress.XtraEditors;
using DroneMissionManager.Forms;

namespace DroneMissionManager.Pages;

// Kontrol panelindeki tek istatistik karosu.
public sealed record DashboardTile(
    string Title, string Value, string Detail, string Icon, string TargetPage)
{
    // Haftalık değişim; geçmişi tutulmayan göstergelerde boştur.
    public IReadOnlyList<double> Trend { get; init; } = Array.Empty<double>();
}

// TileControl kalıtımı: karolar pencere genişliğine göre bir veya iki satıra dizilir
// ve tıklanınca ilgili sayfayı açar.
internal sealed class DashboardTiles : TileControl
{
    private const int Gap = 10;
    private const int MinimumTileWidth = 172;
    private const int MaximumTileSize = 112;
    private const int CompactTileSize = 96;

    // Sıra: başlık, değer, ayrıntı.
    private static readonly Font[] NormalFonts = CreateFonts(9.5F, 20F, 9F);
    private static readonly Font[] CompactFonts = CreateFonts(8.5F, 14F, 8F);
    private readonly TileGroup group = new();
    private readonly Dictionary<TileItemElement, Image> trends = new();

    private static Font[] CreateFonts(float title, float value, float detail) =>
    [
        AppFonts.Body(title, FontStyle.Bold),
        AppFonts.Heading(value),
        AppFonts.Body(detail)
    ];

    public DashboardTiles(Action<string> navigate)
    {
        AllowDrag = false;
        ShowGroupText = false;
        AllowSelectedItem = false;
        Orientation = Orientation.Horizontal;
        HorizontalContentAlignment = HorzAlignment.Near;
        VerticalContentAlignment = VertAlignment.Top;
        IndentBetweenItems = Gap;
        IndentBetweenGroups = 0;
        Padding = new Padding(0);
        ItemPadding = new Padding(12, 6, 10, 6);
        Groups.Add(group);
        ItemClick += (sender, e) => navigate((string)e.Item.Tag);
    }

    public void SetTiles(IEnumerable<DashboardTile> tiles)
    {
        BeginUpdate();
        foreach (Image image in trends.Values)
            image.Dispose();
        trends.Clear();
        foreach (TileItem old in group.Items.Cast<TileItem>().ToList())
        {
            group.Items.Remove(old);
            old.Dispose();
        }
        foreach (DashboardTile tile in tiles)
            group.Items.Add(CreateItem(tile));
        EndUpdate();
    }

    // Karolar için gereken yükseklik; sayfa satır yüksekliğini buna göre ayarlar.
    public int RequiredHeight { get; private set; } = 120;

    public void ArrangeTiles(int width)
    {
        int count = group.Items.Count;
        if (count == 0 || width <= 0)
            return;

        int columns = width / count >= MinimumTileWidth ? count : (count + 1) / 2;
        int rows = (count + columns - 1) / columns;
        int tileWidth = (width - Gap * (columns - 1) - 4) / columns;

        RowCount = rows;
        ItemSize = Math.Min((tileWidth - Gap) / 2,   // geniş karo iki birimdir
            MaximumTileSize);
        ApplyFonts(compact: ItemSize < CompactTileSize);
        Invalidate();
        RequiredHeight = rows * ItemSize + (rows - 1) * Gap + 6;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Invalidate();   // karolar yeni boyuta göre yeniden yerleşir
    }

    private TileItem CreateItem(DashboardTile tile)
    {
        TileItem item = new() { ItemSize = TileItemSize.Wide, Tag = tile.TargetPage };
        item.AppearanceItem.Normal.BackColor = UiTheme.SurfaceDarkElevated;
        item.AppearanceItem.Normal.BorderColor = UiTheme.BorderDark;
        item.AppearanceItem.Hovered.BackColor = UiTheme.SurfaceDarkHover;
        item.AppearanceItem.Hovered.BorderColor = UiTheme.Blue600;

        // Sıra önemlidir: ApplyFonts başlık, değer ve ayrıntıyı bu sırayla bulur.
        item.Elements.Add(CreateText(tile.Title, UiTheme.TextSecondaryDark, TileItemContentAlignment.TopLeft));
        item.Elements.Add(CreateText(tile.Value, UiTheme.TextPrimaryDark, TileItemContentAlignment.MiddleLeft));
        item.Elements.Add(CreateText(tile.Detail, UiTheme.TextSecondaryDark, TileItemContentAlignment.BottomLeft));

        TileItemElement icon = new() { ImageAlignment = TileItemContentAlignment.TopRight };
        icon.ImageOptions.SvgImage = AppIcons.Get(tile.Icon);
        icon.ImageOptions.SvgImageSize = new Size(24, 24);
        item.Elements.Add(icon);

        if (tile.Trend.Any(value => value > 0))
        {
            TileItemElement trend = new() { ImageAlignment = TileItemContentAlignment.BottomRight };
            trends[trend] = DrawTrend(tile.Trend);
            item.Elements.Add(trend);
        }

        item.SuperTip = new SuperToolTip();
        item.SuperTip.Items.AddTitle($"{tile.Title}: {tile.Value}");
        item.SuperTip.Items.Add($"{tile.Detail}\n{tile.TargetPage} sayfasını açar.");
        return item;
    }

    // Karonun köşesindeki küçük haftalık çizgi.
    private static Bitmap DrawTrend(IReadOnlyList<double> values)
    {
        Bitmap image = new(64, 26);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        double maximum = values.Max();
        PointF[] points = values.Select((value, i) => new PointF(
            2 + i * 58F / (values.Count - 1), 22 - (float)(value / maximum * 18))).ToArray();

        using SolidBrush fill = new(Color.FromArgb(45, UiTheme.Blue600));
        graphics.FillPolygon(fill, points.Append(new PointF(60, 25)).Append(new PointF(2, 25)).ToArray());
        using Pen line = new(UiTheme.Blue600, 2F);
        graphics.DrawLines(line, points);
        using SolidBrush dot = new(UiTheme.TextPrimaryDark);
        graphics.FillEllipse(dot, points[^1].X - 2.5F, points[^1].Y - 2.5F, 5, 5);
        return image;
    }

    private static TileItemElement CreateText(string text, Color color, TileItemContentAlignment alignment)
    {
        TileItemElement element = new() { Text = text, TextAlignment = alignment };
        element.Appearance.Normal.ForeColor = color;
        element.Appearance.Hovered.ForeColor = color;
        return element;
    }

    // Küçük karolarda üç satır üst üste binmesin diye yazılar küçülür, çizgi gizlenir.
    private void ApplyFonts(bool compact)
    {
        Font[] fonts = compact ? CompactFonts : NormalFonts;
        foreach (var (element, image) in trends)
            element.ImageOptions.Image = compact ? null : image;   // dar karoda yazıya yer kalsın
        foreach (TileItem item in group.Items)
        {
            for (int i = 0; i < fonts.Length; i++)
            {
                item.Elements[i].Appearance.Normal.Font = fonts[i];
                item.Elements[i].Appearance.Hovered.Font = fonts[i];
            }
        }
    }
}
