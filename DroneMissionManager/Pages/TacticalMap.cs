using DevExpress.XtraEditors;
using DevExpress.XtraMap;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Çevrimdışı harita: Elazığ ve çevresi ayrıntılı (OpenStreetMap), Türkiye il sınırları
// sade (Natural Earth). Görev noktası, konum metnindeki il veya ilçenin merkezidir;
// İHA'nın canlı konumu değildir.
internal sealed class TacticalMap : MapControl, IThemeAware
{
    private static readonly GeoPoint CountryTopLeft = new(42.3, 25.5);
    private static readonly GeoPoint CountryBottomRight = new(35.7, 44.9);
    private static readonly GeoPoint RegionTopLeft = new(39.32, 38.2);
    private static readonly GeoPoint RegionBottomRight = new(38.22, 40.55);

    private readonly MapItemStorage country = new();
    private readonly MapItemStorage region = new();
    private readonly MapItemStorage water = new();
    private readonly MapItemStorage roads = new();
    private readonly MapItemStorage routes = new();
    private readonly MapItemStorage tracks = new();
    // Seçili görevin uçuş günlüklerinde kayıtlı koordinatlar (gerçek kayıt; yoksa boş).
    private IReadOnlyList<(string Flight, List<GeoPoint> Points)> recorded = Array.Empty<(string, List<GeoPoint>)>();
    private readonly MapItemStorage labels = new();
    private readonly MapItemStorage markers = new();
    private readonly VectorItemsLayer detailLayer;
    private readonly MapOverlayTextItem summary = new();
    private readonly MapOverlayTextItem credit = new() { Text = "Harita: © OpenStreetMap katkıcıları, Natural Earth" };
    private readonly MapOverlay hud = new() { Alignment = ContentAlignment.BottomLeft, Margin = new Padding(8), Padding = new Padding(10, 6, 10, 6) };
    private readonly MapOverlay attribution = new() { Alignment = ContentAlignment.BottomRight, Margin = new Padding(4), Padding = new Padding(6, 2, 6, 2) };
    private IReadOnlyCollection<Mission> missions = Array.Empty<Mission>();
    private MapPlace? focusedPlace;
    private Province? focusedProvince;
    private bool showNames = true;
    private readonly List<MapCustomElement> missionLabels = new();
    private readonly List<MapCustomElement> placeLabels = new();
    // Mahalle ve önemli yer noktaları yalnızca şehir ölçeğinde (yakınlaştırınca) görünür.
    private readonly List<(MapItem Item, bool Landmark)> zoomedItems = new();
    private const double NeighborhoodZoom = 9.6, LandmarkZoom = 8.9;
    private string arrangedView = "";

    // Görev adı işaretin sağ üst, sağ alt, sol üst, sol alt ve yanlarından ilk boş olana konur.
    private static readonly MapPoint[] Placements =
        { new(0, 1.25), new(0, -0.25), new(1, 1.25), new(1, -0.25), new(0, 0.5), new(1, 0.5) };

    public event Action<Province, ProvinceMissions?>? ProvinceClicked;

    public TacticalMap()
    {
        Dock = DockStyle.Fill;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        NavigationPanelOptions.Visible = false;
        MinZoomLevel = 1;
        MaxZoomLevel = 12;
        SelectionMode = ElementSelectionMode.None;
        Layers.Add(new VectorItemsLayer { Data = country });
        Layers.Add(new VectorItemsLayer { Data = region });
        Layers.Add(new VectorItemsLayer { Data = water, EnableHighlighting = false });
        detailLayer = new VectorItemsLayer { Data = roads, EnableHighlighting = false };
        Layers.Add(detailLayer);
        Layers.Add(new VectorItemsLayer { Data = routes, EnableHighlighting = false });
        Layers.Add(new VectorItemsLayer { Data = tracks, EnableHighlighting = false });
        Layers.Add(new VectorItemsLayer { Data = labels, EnableHighlighting = false });
        Layers.Add(new VectorItemsLayer { Data = markers, EnableHighlighting = false });
        hud.Items.Add(summary);
        attribution.Items.Add(credit);
        Overlays.Add(hud);
        Overlays.Add(attribution);

        RegionMap map = ProvinceCatalog.Region;
        HashSet<string> detailed = map.Provinces.Select(p => p.Name).ToHashSet();
        foreach (Province province in ProvinceCatalog.All.Where(p => !detailed.Contains(p.Name)))
            foreach (var border in province.Borders)
                country.Items.Add(Polygon(border, province, province.Name));
        foreach (RegionShape shape in map.Provinces)
        {
            Province? province = ProvinceCatalog.All.FirstOrDefault(p => p.Name == shape.Name);
            foreach (var ring in shape.Rings)
                region.Items.Add(Polygon(ring, province, shape.Name));
        }
        foreach (RegionShape lake in map.Lakes)
            foreach (var ring in lake.Rings)
                water.Items.Add(Polygon(ring, null, lake.Name));
        foreach (var (main, line) in map.Roads)
        {
            MapPolyline road = new() { Tag = main };
            foreach (var (lat, lon) in line)
                road.Points.Add(new GeoPoint(lat, lon));
            roads.Items.Add(road);
        }

        MapItemClick += (sender, e) =>
        {
            if (e.Item.Tag is Province province)
                ProvinceClicked?.Invoke(province,
                    ProvinceCatalog.Group(missions).FirstOrDefault(group => group.Province == province));
        };
        OverlaysArranged += (sender, e) =>
        {
            if (ViewKey() != arrangedView)
                ArrangeLabels();
        };
        HandleCreated += (sender, e) => ArrangeSoon();
        ApplyTheme(UiTheme.IsDark);
    }

    public bool ShowsRegion { get; private set; } = true;

    public void ShowMissions(IReadOnlyCollection<Mission> items)
    {
        missions = items;
        ApplyTheme(UiTheme.IsDark);
    }

    // Seçili görevin yeri vurgulanır; yer bölge dışındaysa Türkiye görünümüne geçilir.
    public void Highlight(Mission? mission)
    {
        focusedPlace = mission == null ? null : ProvinceCatalog.Locate(mission);
        focusedProvince = focusedPlace?.Province;
        if (focusedPlace != null && ShowsRegion && !InRegion(focusedPlace))
            ShowRegion(false);
        ApplyTheme(UiTheme.IsDark);
    }

    // Uçuş günlüklerindeki koordinatlardan çizilen kayıtlı iz. Koordinat yoksa hiçbir şey çizilmez;
    // canlı takip değildir, kayıtların sonradan gösterimidir.
    public void ShowTracks(IReadOnlyList<(string Flight, List<GeoPoint> Points)> items)
    {
        recorded = items;
        DrawTracks();
    }

    private void DrawTracks()
    {
        tracks.Items.Clear();
        foreach ((string flight, List<GeoPoint> points) in recorded.Where(t => t.Points.Count > 0))
        {
            if (points.Count > 1)
            {
                MapPolyline line = new() { Stroke = UiTheme.Green600, StrokeWidth = 3, ToolTipPattern = $"{flight} · kayıtlı uçuş izi ({points.Count} nokta)" };
                foreach (GeoPoint point in points)
                    line.Points.Add(point);
                tracks.Items.Add(line);
            }
            tracks.Items.Add(new MapDot { Location = points[0], Size = 9, Fill = UiTheme.Green600, Stroke = UiTheme.Workspace, StrokeWidth = 2, ToolTipPattern = $"{flight} · ilk kayıtlı konum" });
            tracks.Items.Add(new MapDot { Location = points[^1], Size = 11, Fill = UiTheme.Workspace, Stroke = UiTheme.Green600, StrokeWidth = 3, ToolTipPattern = $"{flight} · son kayıtlı konum (anlık konum değildir)" });
        }
    }

    public void Highlight(Province? province)
    {
        focusedProvince = province;
        focusedPlace = null;
        ApplyTheme(UiTheme.IsDark);
    }

    public void ShowRegion(bool regionView)
    {
        ShowsRegion = regionView;
        FitView();
        ApplyTheme(UiTheme.IsDark);
    }

    public void FitView()
    {
        if (Width <= 50 || Height <= 50)
            return;
        if (ShowsRegion) ZoomToRegion(RegionTopLeft, RegionBottomRight, 0.02, false);
        else ZoomToRegion(CountryTopLeft, CountryBottomRight, 0.02, false);
    }

    private static bool InRegion(MapPlace place) =>
        place.Latitude <= RegionTopLeft.Latitude && place.Latitude >= RegionBottomRight.Latitude &&
        place.Longitude >= RegionTopLeft.Longitude && place.Longitude <= RegionBottomRight.Longitude;

    public void ApplyTheme(bool dark)
    {
        List<PlaceMissions> groups = ProvinceCatalog.GroupByPlace(missions);
        HashSet<string> active = groups.Select(group => group.Place.Province.Name).ToHashSet();
        string center = ProvinceCatalog.Region.Center.Province.Name;
        Color land = UiTheme.SurfaceDarkElevated;
        Color home = Blend(UiTheme.SurfaceDarkElevated, UiTheme.Cyan, dark ? 0.13 : 0.10);

        SuspendRender();
        BackColor = UiTheme.Workspace;
        foreach (MapPolygon polygon in country.Items.Concat(region.Items).OfType<MapPolygon>())
        {
            string name = (string)polygon.Attributes["name"].Value;
            bool focused = focusedProvince?.Name == name && focusedPlace == null;
            bool isHome = name == center;
            polygon.Fill = focused ? UiTheme.SelectedDark : isHome ? home
                : active.Contains(name) && !ShowsRegion ? UiTheme.Blue100 : land;
            polygon.Stroke = focused ? UiTheme.Blue600 : isHome ? UiTheme.Cyan : UiTheme.BorderDark;
            polygon.StrokeWidth = focused || isHome ? 2 : 1;
            polygon.HighlightedFill = UiTheme.SurfaceDarkHover;
            polygon.HighlightedStroke = UiTheme.TextSecondaryDark;
        }
        Color lake = dark ? ColorTranslator.FromHtml("#163A5E") : ColorTranslator.FromHtml("#BFD8EE");
        foreach (MapPolygon polygon in water.Items.OfType<MapPolygon>())
        {
            polygon.Fill = lake;
            polygon.Stroke = dark ? ColorTranslator.FromHtml("#2A5C8A") : ColorTranslator.FromHtml("#8DB8DC");
        }
        foreach (MapPolyline road in roads.Items.OfType<MapPolyline>())
        {
            road.Stroke = Color.FromArgb((bool)road.Tag ? 150 : 90, UiTheme.TextSecondaryDark);
            road.StrokeWidth = (bool)road.Tag ? 2 : 1;
        }
        detailLayer.Visible = ShowsRegion;

        labels.Items.Clear();
        placeLabels.Clear();
        missionLabels.Clear();
        zoomedItems.Clear();
        if (ShowsRegion && showNames)
            AddRegionLabels(groups.Select(group => group.Place.Name).ToHashSet(),
                groups.Any(group => group.Place == ProvinceCatalog.Region.Center));

        // Planlanan rotalar: kalkıştan hedefe kesikli düz çizgi. Gerçek uçuş izi değildir.
        routes.Items.Clear();
        List<MissionRoute> planned = missions.Select(ProvinceCatalog.Route).OfType<MissionRoute>().ToList();
        foreach (MissionRoute route in planned)
            AddRoute(route);

        markers.Items.Clear();
        foreach (PlaceMissions group in groups)
            AddMarker(group);

        int placed = groups.Sum(group => group.Missions.Count);
        int inRegion = groups.Where(group => InRegion(group.Place)).Sum(group => group.Missions.Count);
        summary.Text = (missions.Count == 0 ? "Görev kaydı yok"
            : ShowsRegion ? $"Elazığ bölgesinde {inRegion} görev · diğer illerde {placed - inRegion}"
            : $"{placed} görev haritada" + (placed < missions.Count ? $" · {missions.Count - placed} görevin yeri belirlenemedi" : ""))
            + (planned.Count > 0 ? $"\n- - -  Planlanan Rota ({planned.Count}) · canlı GPS bağlı değil" : "");
        summary.TextStyle.Font = AppFonts.Installed(9F, FontStyle.Bold);
        summary.TextStyle.TextColor = UiTheme.TextPrimaryDark;
        hud.BackgroundStyle.Fill = Color.FromArgb(230, UiTheme.SurfaceDark);
        credit.TextStyle.Font = AppFonts.Installed(7F);
        credit.TextStyle.TextColor = UiTheme.TextSecondaryDark;
        attribution.BackgroundStyle.Fill = Color.FromArgb(200, UiTheme.SurfaceDark);
        ResumeRender();
        ArrangeSoon();
    }

    private string ViewKey() => $"{ZoomLevel:F3}|{CenterPoint}|{Width}x{Height}";

    private void ArrangeSoon()
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke(ArrangeLabels);
    }

    // Etiketler ekran koordinatında yerleştirilir: görev adları birbirine binmez, görev
    // adlarıyla çakışan ilçe veya göl adı gizlenir. Yakınlaştırma değişince yeniden hesaplanır.
    private void ArrangeLabels()
    {
        if (IsDisposed || Width <= 50 || Height <= 50)
            return;
        arrangedView = ViewKey();
        // Haritanın üstündeki düğmeler de dolu sayılır; etiket görünür alanın dışına taşmaz.
        List<Rectangle> taken = Controls.Cast<Control>().Where(control => control.Visible).Select(control => control.Bounds).ToList();
        int radius = UiKit.Scale(6);
        foreach (MapDot dot in markers.Items.OfType<MapDot>())
        {
            Point point = ToScreen(dot.Location);
            taken.Add(new Rectangle(point.X - radius, point.Y - radius, radius * 2, radius * 2));
        }
        List<Rectangle> placed = new();
        foreach (MapCustomElement label in missionLabels)
        {
            Point point = ToScreen(label.Location);
            MapPoint chosen = Placements[0];
            bool fits = false;
            foreach (MapPoint origin in Placements)
                if (ClientRectangle.Contains(TextBox(label, point, origin)) && !taken.Any(TextBox(label, point, origin).IntersectsWith))
                {
                    chosen = origin;
                    fits = true;
                    break;
                }
            if (!fits)
            {
                // Hiçbir yön boş değilse başka bir görev etiketiyle en az çakışan yön seçilir;
                // yine de üst üste binerse etiket gizlenir (işaretin araç ipucu görev adını gösterir).
                chosen = Placements.OrderBy(origin => placed.Sum(box => Overlap(box, TextBox(label, point, origin)))).First();
            }
            Rectangle final = TextBox(label, point, chosen);
            label.RenderOrigin = chosen;
            label.Visible = fits || !placed.Any(final.IntersectsWith);
            if (!label.Visible)
                continue;
            taken.Add(final);
            placed.Add(final);
        }
        // Mahalleler ancak şehir ölçeğinde görünür; uzak görünümde haritayı doldurmazlar.
        HashSet<MapItem> hidden = new();
        foreach (var (item, landmark) in zoomedItems)
        {
            item.Visible = ZoomLevel >= (landmark ? LandmarkZoom : NeighborhoodZoom);
            if (!item.Visible)
                hidden.Add(item);
        }
        foreach (MapCustomElement label in placeLabels)
        {
            if (hidden.Contains(label))
                continue;
            Rectangle box = TextBox(label, ToScreen(label.Location), label.RenderOrigin);
            label.Visible = !taken.Any(box.IntersectsWith);
            if (label.Visible)
                taken.Add(box);
        }
    }

    // Web Mercator: harita genişliği yakınlaştırma düzeyiyle ikiye katlanır.
    // (MapControl'ün kendi dönüşümü görünüm çizilmeden önce eski değeri verebiliyor.)
    private Point ToScreen(DevExpress.Map.CoordPoint location)
    {
        GeoPoint point = (GeoPoint)location, center = (GeoPoint)CenterPoint;
        double world = InitialMapSize.Width * Math.Pow(2, ZoomLevel - 1);
        double x = Width / 2.0 + (point.Longitude - center.Longitude) / 360 * world;
        double y = Height / 2.0 + (MercatorY(center.Latitude) - MercatorY(point.Latitude)) * world;
        return new Point((int)x, (int)y);
    }

    private static double MercatorY(double latitude)
    {
        double radians = latitude * Math.PI / 180;
        return Math.Log(Math.Tan(Math.PI / 4 + radians / 2)) / (2 * Math.PI);
    }

    private static int Overlap(Rectangle a, Rectangle b)
    {
        Rectangle common = Rectangle.Intersect(a, b);
        return common.IsEmpty ? 0 : common.Width * common.Height;
    }

    private static Rectangle TextBox(MapCustomElement label, Point anchor, MapPoint origin)
    {
        Size text = TextRenderer.MeasureText(label.Text, label.Font);
        int width = text.Width + label.Padding.Horizontal;
        int height = text.Height + label.Padding.Vertical;
        Rectangle box = new((int)(anchor.X - origin.X * width) + label.Padding.Left,
            (int)(anchor.Y - origin.Y * height) + label.Padding.Top, text.Width, text.Height);
        box.Inflate(2, 0);
        return box;
    }

    // İlçe merkezleri, göl adları ve il merkezi: sabit coğrafi yerler.
    // Görev işaretinin bulunduğu yerin adı yazılmaz; işaretin kendi etiketi vardır.
    private void AddRegionLabels(HashSet<string> occupied, bool centerOccupied)
    {
        // placeLabels önem sırasındadır: il merkezi, göller, ilçeler.
        RegionMap map = ProvinceCatalog.Region;
        GeoPoint city = new(map.Center.Latitude, map.Center.Longitude);
        if (!centerOccupied)
            AddPlaceLabel(Label(city, "Elazığ Merkez", AppFonts.Installed(9F, FontStyle.Bold), UiTheme.TextPrimaryDark, 11));
        foreach (RegionShape lake in map.Lakes.Where(l => l.Label != null))
            AddPlaceLabel(Label(new GeoPoint(lake.Label!.Value.Lat, lake.Label.Value.Lon), lake.Name,
                AppFonts.Installed(8F, FontStyle.Italic), UiUiLake(), 0, center: true));
        foreach (MapPlace district in map.Districts)
        {
            GeoPoint point = new(district.Latitude, district.Longitude);
            labels.Items.Add(new MapDot { Location = point, Size = 5, Fill = UiTheme.TextSecondaryDark, Stroke = UiTheme.Workspace, StrokeWidth = 1 });
            if (!occupied.Contains(district.Name))
                AddPlaceLabel(Label(point, district.Name, AppFonts.Installed(8F), UiTheme.TextSecondaryDark, 9));
        }
        labels.Items.Add(new MapDot { Location = city, Size = 9, Fill = UiTheme.Cyan, Stroke = UiTheme.Workspace, StrokeWidth = 2 });

        // Önemli yerler (kale, havaalanı, üniversite...) ve mahalleler: en düşük öncelik.
        Color landmark = UiTheme.Amber600;
        foreach (MapPlace place in map.Places.OrderByDescending(p => p.IsLandmark))
        {
            if (occupied.Contains(place.Name))
                continue;
            GeoPoint point = new(place.Latitude, place.Longitude);
            MapDot dot = new()
            {
                Location = point, Size = place.IsLandmark ? 7 : 4,
                Fill = place.IsLandmark ? landmark : Color.FromArgb(170, UiTheme.TextSecondaryDark),
                Stroke = UiTheme.Workspace, StrokeWidth = 1, ToolTipPattern = place.Label
            };
            MapCustomElement label = Label(point, place.Name,
                AppFonts.Installed(place.IsLandmark ? 7.5F : 7F, place.IsLandmark ? FontStyle.Bold : FontStyle.Regular),
                place.IsLandmark ? landmark : UiTheme.TextSecondaryDark, 7);
            labels.Items.Add(dot);
            AddPlaceLabel(label);
            zoomedItems.Add((dot, place.IsLandmark));
            zoomedItems.Add((label, place.IsLandmark));
        }
    }

    private void AddRoute(MissionRoute route)
    {
        bool active = route.Mission.Status == "In Progress";
        Color color = StatusStyle.ColorOf(StatusStyle.KindOf(StatusName(route.Mission)));
        string tip = $"{route.Mission.Name}\nPlanlanan rota: {route.Origin.Path} → {route.Destination.Path}\n" +
                     "Kalkış ve hedef arasındaki düz çizgidir; canlı GPS izi değildir.";
        // Kesikli çizgi: rota 2 km'lik parçalara bölünür, parçalar arası boş bırakılır.
        double lat1 = route.Origin.Latitude, lon1 = route.Origin.Longitude;
        double lat2 = route.Destination.Latitude, lon2 = route.Destination.Longitude;
        double km = Math.Sqrt(Math.Pow((lat2 - lat1) * 111, 2) + Math.Pow((lon2 - lon1) * 87, 2));
        int pieces = Math.Clamp((int)(km / 1.6), 6, 400);
        for (int i = 0; i < pieces; i += 2)
        {
            double a = (double)i / pieces, b = Math.Min(1, (i + 1.0) / pieces);
            MapPolyline dash = new()
            {
                Stroke = Color.FromArgb(active ? 255 : 200, color), StrokeWidth = active ? 3 : 2, ToolTipPattern = tip
            };
            dash.Points.Add(new GeoPoint(lat1 + (lat2 - lat1) * a, lon1 + (lon2 - lon1) * a));
            dash.Points.Add(new GeoPoint(lat1 + (lat2 - lat1) * b, lon1 + (lon2 - lon1) * b));
            routes.Items.Add(dash);
        }
        routes.Items.Add(new MapDot
        {
            Location = new GeoPoint(lat1, lon1), Size = 10, Fill = UiTheme.Workspace, Stroke = color, StrokeWidth = 2,
            ToolTipPattern = $"Kalkış: {route.Origin.Path}\n{route.Mission.Name}"
        });
    }

    private void AddPlaceLabel(MapCustomElement label)
    {
        placeLabels.Add(label);
        labels.Items.Add(label);
    }

    private static Color UiUiLake() => UiTheme.IsDark ? ColorTranslator.FromHtml("#8FB6DA") : ColorTranslator.FromHtml("#2F6496");

    private static MapCustomElement Label(GeoPoint point, string text, Font font, Color color, int offset, bool center = false) => new()
    {
        Location = point,
        Text = text,
        TextColor = color,
        TextGlowColor = UiTheme.Workspace,
        Font = font,
        RenderOrigin = center ? new MapPoint(0.5, 0.5) : new MapPoint(0, 0.5),
        Padding = new Padding(UiKit.Scale(offset), 0, 0, 0),
        BackgroundDrawingMode = ElementState.None
    };

    private void AddMarker(PlaceMissions group)
    {
        // Yerin rengi, önce süren sonra planlanan görevin durumudur.
        Mission main = group.Missions.OrderBy(m => m.Status switch
        {
            "In Progress" => 0,
            "Planned" => 1,
            "Completed" => 2,
            _ => 3
        }).First();
        Color color = StatusStyle.ColorOf(StatusStyle.KindOf(StatusName(main)));
        bool focused = focusedPlace != null && focusedPlace.Name == group.Place.Name;
        GeoPoint location = new(group.Place.Latitude, group.Place.Longitude);
        string tip = $"{group.Place.Label}\n" + string.Join("\n",
            group.Missions.Take(6).Select(m => $"{m.Name} · {StatusName(m)}"));

        // Süren görevin yeri dış halkayla vurgulanır (görev kaydının durumu; canlı konum değildir).
        bool active = main.Status == "In Progress";
        if (active)
            AddDot(location, 46, Color.FromArgb(28, UiTheme.Cyan), Color.FromArgb(150, UiTheme.Cyan), group.Place.Province, tip);
        AddDot(location, focused ? 34 : 24, Color.FromArgb(focused ? 90 : 55, color), focused ? UiTheme.Cyan : color, group.Place.Province, tip);
        AddDot(location, 11, color, UiTheme.Workspace, group.Place.Province, tip);
        if (!showNames)
            return;
        string name = group.Missions.Count == 1 ? group.Missions[0].Name : $"{group.Missions.Count} görev";
        if (active && ShowsRegion)
            name = "▶ " + name;
        if (!ShowsRegion)
            name = group.Missions.Count == 1 ? group.Place.Name : $"{group.Place.Name} ({group.Missions.Count})";
        MapCustomElement label = new()
        {
            Location = location,
            Tag = group.Place.Province,
            ToolTipPattern = tip,
            Text = name,
            TextColor = UiTheme.TextPrimaryDark,
            TextGlowColor = UiTheme.Workspace,
            Font = AppFonts.Installed(8.5F, FontStyle.Bold),
            RenderOrigin = Placements[0],
            Padding = new Padding(UiKit.Scale(10), 0, UiKit.Scale(10), 0),
            BackgroundDrawingMode = ElementState.None
        };
        missionLabels.Add(label);
        markers.Items.Add(label);
    }

    private void AddDot(GeoPoint location, int size, Color fill, Color stroke, Province province, string tip) =>
        markers.Items.Add(new MapDot
        {
            Location = location, Size = size, Fill = fill, Stroke = stroke, StrokeWidth = 2,
            Tag = province, ToolTipPattern = tip
        });

    private static MapPolygon Polygon(List<(double Lat, double Lon)> ring, Province? province, string name)
    {
        MapPolygon polygon = new() { Tag = province, ToolTipPattern = name };
        polygon.Attributes.Add(new MapItemAttribute { Name = "name", Value = name });
        foreach (var (lat, lon) in ring)
            polygon.Points.Add(new GeoPoint(lat, lon));
        return polygon;
    }

    private static Color Blend(Color a, Color b, double amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));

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
        FitView();
        attribution.Alignment = Width < UiKit.Scale(640) ? ContentAlignment.TopLeft : ContentAlignment.BottomRight;
        bool roomy = Math.Min(Width, Height * 2) >= UiKit.Scale(340);
        if (roomy == showNames)
            return;
        showNames = roomy;
        ApplyTheme(UiTheme.IsDark);
    }
}

// Harita ve üstündeki düğmeler: yakınlaştır, uzaklaştır, Elazığ / Türkiye görünümü.
internal sealed class MissionMap : Panel, IThemeAware
{
    public const string Explanation = "Koordinat girilmişse tam nokta, yoksa il/ilçe merkezi · yeşil çizgi: günlüklerdeki kayıtlı iz · canlı GPS değildir";

    private readonly TacticalMap map = new();
    private readonly FlowLayoutPanel tools = new()
    {
        FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        BackColor = Color.Transparent, Anchor = AnchorStyles.Top | AnchorStyles.Right
    };
    private readonly SimpleButton viewButton;

    public MissionMap()
    {
        Dock = DockStyle.Fill;
        Controls.Add(map);
        tools.Controls.Add(Tool(AppIcons.ZoomIn, "Yakınlaştır", () => map.ZoomIn()));
        tools.Controls.Add(Tool(AppIcons.ZoomOut, "Uzaklaştır", () => map.ZoomOut()));
        tools.Controls.Add(Tool(AppIcons.Target, "Görünümü ortala", () => map.FitView()));
        viewButton = Tool(AppIcons.Globe, "Türkiye görünümü", ToggleView);
        tools.Controls.Add(viewButton);
        map.Controls.Add(tools);
        map.Resize += (sender, e) => tools.Location = new Point(map.Width - tools.Width - 8, 8);
        map.ProvinceClicked += (province, group) => ProvinceClicked?.Invoke(province, group);
    }

    public event Action<Province, ProvinceMissions?>? ProvinceClicked;

    public void ShowMissions(IReadOnlyCollection<Mission> items) => map.ShowMissions(items);
    public void Highlight(Mission? mission) { map.Highlight(mission); UpdateViewButton(); }
    public void ShowTracks(IReadOnlyList<(string Flight, List<GeoPoint> Points)> items) => map.ShowTracks(items);
    public void Highlight(Province? province) => map.Highlight(province);

    private void ToggleView()
    {
        map.ShowRegion(!map.ShowsRegion);
        UpdateViewButton();
    }

    private void UpdateViewButton()
    {
        viewButton.ImageOptions.SvgImage = AppIcons.Get(map.ShowsRegion ? AppIcons.Globe : AppIcons.Pin);
        viewButton.ToolTip = map.ShowsRegion ? "Türkiye görünümü" : "Elazığ görünümü";
    }

    private static SimpleButton Tool(string icon, string tip, Action click)
    {
        SimpleButton button = UiKit.CreateButton("", click);
        button.Size = UiKit.Scale(32, 32);
        button.Margin = new Padding(0, 0, 0, 6);
        button.ToolTip = tip;
        button.ImageOptions.SvgImage = AppIcons.Get(icon);
        return button;
    }

    public void ApplyTheme(bool dark)
    {
        map.ApplyTheme(dark);
        foreach (SimpleButton button in tools.Controls.OfType<SimpleButton>())
        {
            UiTheme.ConfigureButton(button);
            button.ImageOptions.SvgImage = AppIcons.Get(button == viewButton
                ? (map.ShowsRegion ? AppIcons.Globe : AppIcons.Pin)
                : button.ToolTip == "Yakınlaştır" ? AppIcons.ZoomIn
                : button.ToolTip == "Uzaklaştır" ? AppIcons.ZoomOut : AppIcons.Target);
        }
    }
}
