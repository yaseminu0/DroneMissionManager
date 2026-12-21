using DevExpress.XtraMap;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Türkiye haritası çevrimdışı çalışır; il sınırları uygulamanın içindedir.
// Noktalar görev konumunda adı geçen ilin merkezidir, canlı İHA konumu değildir.
internal sealed class TacticalMap : MapControl, IThemeAware
{
    public const string Explanation = "İl merkezleri gösterilir · canlı konum değildir";

    private static readonly GeoPoint TopLeft = new(42.3, 25.5);
    private static readonly GeoPoint BottomRight = new(35.7, 44.9);

    private readonly MapItemStorage provinces = new();
    private readonly MapItemStorage markers = new();
    private readonly MapOverlayTextItem summary = new();
    private readonly MapOverlay hud = new()
    {
        Alignment = ContentAlignment.BottomLeft, Margin = new Padding(8), Padding = new Padding(10, 6, 10, 6)
    };
    private IReadOnlyCollection<Mission> missions = Array.Empty<Mission>();
    private Province? focused;
    private bool showNames = true;     // küçük haritada adlar yalnızca ipucunda görünür

    public event Action<Province, ProvinceMissions?>? ProvinceClicked;

    public TacticalMap()
    {
        Dock = DockStyle.Fill;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        NavigationPanelOptions.Visible = false;
        MinZoomLevel = 1;
        MaxZoomLevel = 9;
        SelectionMode = ElementSelectionMode.None;
        Layers.Add(new VectorItemsLayer { Data = provinces });
        Layers.Add(new VectorItemsLayer { Data = markers, EnableHighlighting = false });
        hud.Items.Add(summary);
        Overlays.Add(hud);

        foreach (Province province in ProvinceCatalog.All)
        {
            foreach (var border in province.Borders)
            {
                MapPolygon polygon = new() { Tag = province, ToolTipPattern = province.Name };
                foreach (var (latitude, longitude) in border)
                    polygon.Points.Add(new GeoPoint(latitude, longitude));
                provinces.Items.Add(polygon);
            }
        }

        MapItemClick += (sender, e) =>
        {
            if (e.Item.Tag is Province province)
                ProvinceClicked?.Invoke(province,
                    ProvinceCatalog.Group(missions).FirstOrDefault(group => group.Province == province));
        };
        ApplyTheme(UiTheme.IsDark);
    }

    public void ShowMissions(IReadOnlyCollection<Mission> items)
    {
        missions = items;
        ApplyTheme(UiTheme.IsDark);
    }

    // Seçili görevin ili vurgulanır; konumdan il bulunamıyorsa vurgu yoktur.
    public void Highlight(Mission? mission) =>
        Highlight(mission == null ? null : ProvinceCatalog.Find(mission.Location));

    public void Highlight(Province? province)
    {
        focused = province;
        ApplyTheme(UiTheme.IsDark);
    }

    public void ApplyTheme(bool dark)
    {
        List<ProvinceMissions> groups = ProvinceCatalog.Group(missions);
        HashSet<Province> active = groups.Select(group => group.Province).ToHashSet();

        SuspendRender();
        BackColor = UiTheme.Workspace;
        foreach (MapPolygon polygon in provinces.Items)
        {
            Province province = (Province)polygon.Tag;
            polygon.Fill = province == focused ? UiTheme.SelectedDark
                : active.Contains(province) ? UiTheme.Blue100 : UiTheme.SurfaceDarkElevated;
            polygon.Stroke = province == focused ? UiTheme.Blue600 : UiTheme.BorderDark;
            polygon.StrokeWidth = province == focused ? 2 : 1;
            polygon.HighlightedFill = UiTheme.SurfaceDarkHover;
            polygon.HighlightedStroke = UiTheme.TextSecondaryDark;
        }

        markers.Items.Clear();
        foreach (ProvinceMissions group in groups)
            AddMarker(group, LabelOnLeft(group.Province, active));

        int placed = groups.Sum(group => group.Missions.Count);
        summary.Text = missions.Count == 0 ? "Görev kaydı yok"
            : placed == missions.Count ? $"{placed} görev haritada"
            : $"{placed} görev haritada · {missions.Count - placed} görevin ili belirlenemedi";
        summary.TextStyle.Font = AppFonts.Installed(9F, FontStyle.Bold);
        summary.TextStyle.TextColor = UiTheme.TextPrimaryDark;
        hud.BackgroundStyle.Fill = UiTheme.SurfaceDark;
        ResumeRender();
    }

    // Hemen doğuda başka bir işaret varsa ad sola yazılır; adlar üst üste binmez.
    private static bool LabelOnLeft(Province province, IEnumerable<Province> others) =>
        others.Any(other => other.Longitude - province.Longitude is > 0 and < 3 &&
                            Math.Abs(other.Latitude - province.Latitude) < 0.6);

    private void AddMarker(ProvinceMissions group, bool labelOnLeft)
    {
        // İlin rengi, önce süren sonra planlanan görevin durumudur.
        Mission main = group.Missions.OrderBy(m => m.Status switch
        {
            "In Progress" => 0,
            "Planned" => 1,
            "Completed" => 2,
            _ => 3
        }).First();
        Color color = StatusStyle.ColorOf(StatusStyle.KindOf(StatusName(main)));
        GeoPoint location = new(group.Province.Latitude, group.Province.Longitude);
        string name = group.Missions.Count == 1
            ? group.Province.Name : $"{group.Province.Name} ({group.Missions.Count})";
        string tip = $"{group.Province.Name}\n" + string.Join("\n",
            group.Missions.Take(6).Select(m => $"{m.Name} · {StatusName(m)}"));

        AddDot(location, 26, Color.FromArgb(60, color), color, group.Province, tip);
        AddDot(location, 11, color, UiTheme.Workspace, group.Province, tip);
        if (!showNames)
            return;
        markers.Items.Add(new MapCustomElement
        {
            Location = location,
            Tag = group.Province,
            ToolTipPattern = tip,
            Text = name,
            TextColor = UiTheme.TextPrimaryDark,
            TextGlowColor = UiTheme.Workspace,
            Font = AppFonts.Installed(8.5F, FontStyle.Bold),
            RenderOrigin = new MapPoint(labelOnLeft ? 1 : 0, 0.5),
            Padding = labelOnLeft ? new Padding(0, 0, UiKit.Scale(13), 0) : new Padding(UiKit.Scale(13), 0, 0, 0),
            BackgroundDrawingMode = ElementState.None
        });
    }

    private void AddDot(GeoPoint location, double size, Color fill, Color stroke, Province province, string tip) =>
        markers.Items.Add(new MapDot
        {
            Location = location, Size = size, Fill = fill, Stroke = stroke, StrokeWidth = 1,
            Tag = province, ToolTipPattern = tip
        });

    private static string StatusName(Mission mission) =>
        DisplayText.Translate(DisplayText.MissionStatuses, mission.Status);

    // Sayfa geçişi, denetimlerden WM_PRINT ile resim ister. MapControl bu sırada bekleyen
    // iletileri çalıştırır ve sayfa kapanmışsa hata verir; geçişte yalnızca zemin çizilir.
    protected override void WndProc(ref Message m)
    {
        const int WmPrint = 0x0317;
        if (m.Msg == WmPrint && m.WParam != IntPtr.Zero)
        {
            using Graphics graphics = Graphics.FromHdc(m.WParam);
            using SolidBrush background = new(UiTheme.Workspace);
            graphics.FillRectangle(background, ClientRectangle);
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width <= 50 || Height <= 50)
            return;

        ZoomToRegion(TopLeft, BottomRight, 0.02, false);
        bool roomy = Math.Min(Width, Height * 2) >= UiKit.Scale(340);
        if (roomy == showNames)
            return;
        showNames = roomy;
        ApplyTheme(UiTheme.IsDark);
    }
}
