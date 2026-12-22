using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Kontrol panelinin Türkiye haritası (çevrimdışı, kendi çizimi). Yalnızca Türkiye'nin il
// sınırları çizilir; komşu ülkeler gösterilmez. Sürükleyerek kaydırılır, tekerlekle imlecin
// olduğu yere yakınlaşılır. Görev işaretleri konum metnindeki il veya ilçenin merkezidir;
// İHA'nın canlı konumu değildir ve haritada da böyle yazar.
internal sealed class OperationsMap : DashControl
{
    // ---- Coğrafya: bir kez okunur, dünya koordinatında (boylam, Mercator enlemi) tutulur ----
    private sealed class Shape
    {
        public Shape(string name, Province? province, GraphicsPath world)
        {
            Name = name;
            Province = province;
            World = world;
            Bounds = world.GetBounds();
        }

        public string Name { get; }
        public Province? Province { get; }
        public GraphicsPath World { get; }
        public RectangleF Bounds { get; }
    }

    private sealed class Geometry
    {
        public List<Shape> Shapes { get; } = new();
        public GraphicsPath Outline { get; } = new(FillMode.Winding);
        public List<GraphicsPath> Lakes { get; } = new();
        public List<(bool Main, PointF[] Line)> Roads { get; } = new();
        public RectangleF Country { get; set; }
    }

    private static readonly Lazy<Geometry> Atlas = new(Build);

    private static double Mercator(double latitude) =>
        Math.Log(Math.Tan(Math.PI / 4 + latitude * Math.PI / 360)) * 180 / Math.PI;

    private static PointF World(double latitude, double longitude) => new((float)longitude, (float)-Mercator(latitude));

    private static Geometry Build()
    {
        Geometry geo = new();
        RegionMap region = ProvinceCatalog.Region;
        HashSet<string> detailed = region.Provinces.Select(p => p.Name).ToHashSet();
        foreach (Province province in ProvinceCatalog.All.Where(p => !detailed.Contains(p.Name)))
            geo.Shapes.Add(new Shape(province.Name, province, Rings(province.Borders)));
        foreach (RegionShape shape in region.Provinces)
            geo.Shapes.Add(new Shape(shape.Name, ProvinceCatalog.All.FirstOrDefault(p => p.Name == shape.Name), Rings(shape.Rings)));
        foreach (Shape shape in geo.Shapes)
            geo.Outline.AddPath(shape.World, false);
        foreach (RegionShape lake in region.Lakes)
            geo.Lakes.Add(Rings(lake.Rings));
        foreach (var (main, line) in region.Roads)
            if (line.Count > 1)
                geo.Roads.Add((main, line.Select(p => World(p.Lat, p.Lon)).ToArray()));
        geo.Country = geo.Shapes.Select(s => s.Bounds).Aggregate(RectangleF.Union);
        return geo;
    }

    private static GraphicsPath Rings(List<List<(double Lat, double Lon)>> rings)
    {
        GraphicsPath path = new(FillMode.Alternate);
        foreach (var ring in rings.Where(r => r.Count >= 3))
            path.AddPolygon(ring.Select(p => World(p.Lat, p.Lon)).ToArray());
        return path;
    }

    // ---- Görev işaretleri ----
    private sealed record Pin(PlaceMissions Group, PointF World, MissionTone Tone, bool Live, int Rank);

    private sealed class Cluster
    {
        public List<Pin> Pins { get; } = new();
        public PointF Screen { get; set; }
        public RectangleF Hit { get; set; }
        public int Count => Pins.Sum(p => p.Group.Missions.Count);
        public bool Single => Pins.Count == 1;
        public bool Live => Pins.Any(p => p.Live);
    }

    private sealed record Link(RectangleF Box, Action Act);

    // ---- Durum ----
    private readonly ContextMenuStrip provinceMenu = new() { ShowImageMargin = false, ShowCheckMargin = true };
    private IReadOnlyList<Mission> missions = Array.Empty<Mission>();
    private Func<Mission, bool> filter = m => m.IsOpen;
    private List<Pin> pins = new();
    private List<MissionRoute> routes = new();
    private Dictionary<string, MissionTone> provinceTones = new();
    private List<(Province Province, int Count)> activeProvinces = new();
    private int unplaced;
    private int dataVersion;

    private float scale;
    private PointF center;
    private float goalScale;
    private PointF goalCenter;
    private bool flying;
    private bool anchored;
    private PointF anchorScreen;
    private PointF anchorWorld;
    private bool userMoved;
    private Size lastSize;

    private Bitmap? baseImage;
    private string baseKey = "";
    private readonly List<(Shape Shape, GraphicsPath Screen, RectangleF Bounds)> screenShapes = new();
    private List<Cluster> clusters = new();
    private string clusterKey = "";
    private readonly List<(RectangleF Box, string Text)> chips = new();

    private string? hoverProvince;
    private Point mouse = new(-1, -1);
    private Cluster? hotCluster;
    private Cluster? tip;
    private bool tipPinned;
    private RectangleF tipBox;
    private readonly List<Link> tipLinks = new();
    private int tipHot = -1;
    private float tipAlpha;
    private long tipHideAt;

    private readonly List<(string Id, Rectangle Box)> chrome = new();
    private string? chromeHot;
    private string? chromePressed;

    private bool dragging;
    private bool dragMoved;
    private Point dragStart;
    private PointF dragCenter;

    public OperationsMap()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        provinceMenu.Renderer = new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false };
    }

    public event Action<Province?>? ProvinceChanged;
    public event Action<int>? MissionOpened;
    public event Action? FullscreenToggled;

    public Province? SelectedProvince { get; private set; }

    private bool fullscreen;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Fullscreen
    {
        get => fullscreen;
        set
        {
            fullscreen = value;
            Invalidate();
        }
    }

    protected override bool UsesPulse => true;

    private float FitCountry => Fit(Atlas.Value.Country).Scale;
    private float Zoom => FitCountry <= 0 ? 1 : scale / FitCountry;

    // ---- Dışarıya açık işlemler ----
    public void SetMissions(IReadOnlyList<Mission> items)
    {
        missions = items;
        Rebuild();
    }

    // Görev süzgeci; null verilirse açık görevler (planlanan ve süren) gösterilir.
    public void SetFilter(Func<Mission, bool>? predicate)
    {
        filter = predicate ?? (m => m.IsOpen);
        tip = null;
        Rebuild();
    }

    public void SelectProvince(Province? province, bool zoom = true)
    {
        bool changed = SelectedProvince?.Name != province?.Name;
        SelectedProvince = province;
        if (zoom)
        {
            if (province == null)
                ResetView();
            else if (Atlas.Value.Shapes.FirstOrDefault(s => s.Name == province.Name) is Shape shape)
                FlyTo(shape.Bounds, 0.55F);
        }
        baseKey = "";
        Invalidate();
        if (changed)
            ProvinceChanged?.Invoke(province);
    }

    public void ResetView()
    {
        userMoved = false;
        FlyTo(Atlas.Value.Country, 0);
    }

    // Gösterilen görevlerin hepsine sığdırır.
    public void FitMissions()
    {
        if (pins.Count == 0)
        {
            ResetView();
            return;
        }
        float minX = pins.Min(p => p.World.X), maxX = pins.Max(p => p.World.X);
        float minY = pins.Min(p => p.World.Y), maxY = pins.Max(p => p.World.Y);
        RectangleF area = RectangleF.FromLTRB(minX, minY, maxX, maxY);
        float spread = Math.Max(1.2F, Math.Max(area.Width, area.Height) * 0.25F);
        userMoved = true;
        FlyTo(RectangleF.Inflate(area, spread, spread * 0.8F), 0);
    }

    public void ZoomBy(float factor, PointF? at = null)
    {
        PointF anchor = at ?? new PointF(Width / 2F, Height / 2F);
        float from = flying ? goalScale : scale;
        goalScale = Math.Clamp(from * factor, FitCountry * 0.8F, FitCountry * 60);
        anchorScreen = anchor;
        anchorWorld = ToWorld(anchor);
        anchored = true;
        flying = true;
        userMoved = true;
        Kick();
    }

    private void Rebuild()
    {
        DateTime now = DateTime.Now;
        List<Mission> shown = missions.Where(filter).ToList();
        pins = ProvinceCatalog.GroupByPlace(shown).Select(group =>
        {
            var ranked = group.Missions.Select(m => (Mission: m, Tone: Dash.ToneOf(m, now)))
                .OrderBy(x => Rank(x.Tone)).ToList();
            MapPlace place = group.Place;
            return new Pin(group, World(place.Latitude, place.Longitude), ranked[0].Tone,
                group.Missions.Any(m => m.Status == "In Progress"), Rank(ranked[0].Tone));
        }).OrderByDescending(p => p.Rank).ToList();
        unplaced = shown.Count - pins.Sum(p => p.Group.Missions.Count);
        routes = shown.Select(ProvinceCatalog.Route).OfType<MissionRoute>().ToList();
        provinceTones = pins.GroupBy(p => p.Group.Place.Province.Name)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Rank).First().Tone);
        activeProvinces = pins.GroupBy(p => p.Group.Place.Province)
            .Select(g => (g.Key, g.Sum(p => p.Group.Missions.Count)))
            .OrderByDescending(x => x.Item2).ThenBy(x => x.Key.Name, StringComparer.Create(Dash.Turkish, true)).ToList();
        dataVersion++;
        baseKey = clusterKey = "";
        if (tip != null)
            tip = null;
        Invalidate();
    }

    private static int Rank(MissionTone tone) => tone switch
    {
        MissionTone.Active => 0,
        MissionTone.Attention => 1,
        MissionTone.Planned => 2,
        MissionTone.Completed => 3,
        _ => 4
    };

    // ---- Görünüm dönüşümü ----
    private PointF ToScreen(PointF world) =>
        new((world.X - center.X) * scale + Width / 2F, (world.Y - center.Y) * scale + Height / 2F);

    private PointF ToWorld(PointF screen) =>
        new((screen.X - Width / 2F) / scale + center.X, (screen.Y - Height / 2F) / scale + center.Y);

    private Matrix ViewMatrix() => new(scale, 0, 0, scale, Width / 2F - center.X * scale, Height / 2F - center.Y * scale);

    // Kenarlardaki düğmeler için boşluk bırakılarak alanı sığdıran ölçek ve merkez.
    private (float Scale, PointF Center) Fit(RectangleF area)
    {
        float left = UiKit.Scale(16), right = UiKit.Scale(58), top = UiKit.Scale(48), bottom = UiKit.Scale(30);
        float width = Math.Max(40, Width - left - right), height = Math.Max(40, Height - top - bottom);
        float s = Math.Min(width / Math.Max(0.01F, area.Width), height / Math.Max(0.01F, area.Height));
        PointF mid = new(area.X + area.Width / 2, area.Y + area.Height / 2);
        PointF target = new(left + width / 2, top + height / 2);
        return (s, new PointF(mid.X - (target.X - Width / 2F) / s, mid.Y - (target.Y - Height / 2F) / s));
    }

    private void FlyTo(RectangleF area, float padding)
    {
        if (Width < 50 || Height < 50)
            return;
        RectangleF padded = RectangleF.Inflate(area, area.Width * padding / 2, area.Height * padding / 2);
        var (s, c) = Fit(padded);
        goalScale = Math.Clamp(s, FitCountry * 0.8F, FitCountry * 60);
        goalCenter = c;
        anchored = false;
        flying = true;
        Kick();
    }

    private void SnapToCountry()
    {
        var (s, c) = Fit(Atlas.Value.Country);
        scale = goalScale = s;
        center = goalCenter = c;
        flying = false;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 50 || Height < 50)
            return;
        if (!userMoved || scale <= 0)
            SnapToCountry();
        else if (lastSize.Width > 0)
        {
            float ratio = Math.Min(Width / (float)lastSize.Width, Height / (float)lastSize.Height);
            scale = Math.Clamp(scale * ratio, FitCountry * 0.8F, FitCountry * 60);
            goalScale = scale;
        }
        lastSize = Size;
        baseKey = clusterKey = "";
    }

    protected override bool Animate()
    {
        bool moving = false;
        if (flying)
        {
            float next = (float)Math.Exp(Math.Log(scale) + (Math.Log(goalScale) - Math.Log(scale)) * 0.2);
            scale = next;
            if (anchored)
                center = new PointF(anchorWorld.X - (anchorScreen.X - Width / 2F) / scale,
                    anchorWorld.Y - (anchorScreen.Y - Height / 2F) / scale);
            else
                center = new PointF(center.X + (goalCenter.X - center.X) * 0.2F, center.Y + (goalCenter.Y - center.Y) * 0.2F);
            bool scaleDone = Math.Abs(Math.Log(goalScale / scale)) < 0.003;
            bool centerDone = anchored || Math.Abs(goalCenter.X - center.X) * scale < 0.5F && Math.Abs(goalCenter.Y - center.Y) * scale < 0.5F;
            if (scaleDone && centerDone)
            {
                scale = goalScale;
                if (!anchored)
                    center = goalCenter;
                flying = false;
            }
            moving = true;
        }
        if (tipHideAt > 0 && Environment.TickCount64 >= tipHideAt && !tipPinned)
        {
            tipHideAt = 0;
            tip = null;
        }
        moving |= Dash.Approach(ref tipAlpha, tip != null ? 1 : 0, 0.25F);
        return moving || tipHideAt > 0;
    }

    protected override void OnPulse()
    {
        foreach (Cluster cluster in clusters.Where(c => c.Live))
        {
            Rectangle box = Rectangle.Round(RectangleF.Inflate(new RectangleF(cluster.Screen, SizeF.Empty), UiKit.Scale(34), UiKit.Scale(34)));
            Invalidate(box);
        }
    }

    // ---- Çizim ----
    private Color Sea => UiTheme.IsDark ? Dash.Mix(UiTheme.Workspace, Color.Black, 0.18) : Dash.Mix(UiTheme.Workspace, UiTheme.BorderDark, 0.25);
    private Color Land => UiTheme.IsDark ? Dash.Mix(UiTheme.SurfaceDarkElevated, UiTheme.SurfaceDark, 0.15) : Dash.Mix(UiTheme.SurfaceDark, UiTheme.Workspace, 0.4);
    private Color Border => UiTheme.IsDark ? Dash.Mix(Land, UiTheme.TextSecondaryDark, 0.26) : Dash.Mix(Land, UiTheme.TextSecondaryDark, 0.35);

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (Width < 50 || Height < 50 || scale <= 0)
        {
            g.Clear(Sea);
            return;
        }
        string key = $"{scale:F4}|{center.X:F5}|{center.Y:F5}|{Width}x{Height}|{UiTheme.IsDark}|{hoverProvince}|{SelectedProvince?.Name}|{dataVersion}";
        if (key != baseKey || baseImage == null)
        {
            RenderBase();
            baseKey = key;
        }
        g.DrawImageUnscaled(baseImage!, 0, 0);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        string ck = $"{scale:F4}|{center.X:F5}|{center.Y:F5}|{Width}x{Height}|{dataVersion}";
        if (ck != clusterKey)
        {
            BuildClusters();
            clusterKey = ck;
        }
        DrawRoutes(g);
        foreach (Cluster cluster in clusters)
            if (cluster.Single)
                DrawPin(g, cluster);
            else
                DrawCluster(g, cluster);
        DrawChips(g);
        DrawChrome(g);
        DrawProvinceHint(g);
        DrawTip(g);
    }

    private void RenderBase()
    {
        if (baseImage == null || baseImage.Size != ClientSize)
        {
            baseImage?.Dispose();
            baseImage = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        }
        using Graphics g = Graphics.FromImage(baseImage);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(Sea);

        // Ortada hafif ışık; kenarlara doğru koyulaşır.
        using (GraphicsPath vignette = new())
        {
            vignette.AddEllipse(-Width * 0.25F, -Height * 0.35F, Width * 1.5F, Height * 1.7F);
            using PathGradientBrush brush = new(vignette)
            {
                CenterColor = Dash.Alpha(UiTheme.IsDark ? UiTheme.Blue600 : Color.White, UiTheme.IsDark ? 22 : 60),
                SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) }
            };
            g.FillPath(brush, vignette);
        }

        // Enlem/boylam ızgarası: ülke dışındaki boşluğa harita hissi verir.
        float step = Zoom >= 4 ? 0.5F : Zoom >= 2 ? 1F : 2F;
        using (Pen grid = new(Dash.Alpha(UiTheme.TextSecondaryDark, UiTheme.IsDark ? 14 : 26)))
        {
            PointF topLeft = ToWorld(PointF.Empty), bottomRight = ToWorld(new PointF(Width, Height));
            for (float lon = (float)Math.Floor(topLeft.X / step) * step; lon <= bottomRight.X; lon += step)
            {
                float x = ToScreen(new PointF(lon, 0)).X;
                g.DrawLine(grid, x, 0, x, Height);
            }
            for (double lat = -10; lat <= 80; lat += step)
            {
                float y = ToScreen(World(lat, 0)).Y;
                if (y >= 0 && y <= Height)
                    g.DrawLine(grid, 0, y, Width, y);
            }
        }

        Geometry geo = Atlas.Value;
        using Matrix matrix = ViewMatrix();
        // Ülkenin çevresinde yumuşak camgöbeği ışık.
        using (GraphicsPath outline = (GraphicsPath)geo.Outline.Clone())
        {
            outline.Transform(matrix);
            foreach (var (width, alpha) in new[] { (UiKit.Scale(14), 10), (UiKit.Scale(8), 16), (UiKit.Scale(4), 26) })
            {
                using Pen glow = new(Dash.Alpha(UiTheme.Cyan, UiTheme.IsDark ? alpha : alpha * 0.7), width) { LineJoin = LineJoin.Round };
                g.DrawPath(glow, outline);
            }
        }

        foreach (var item in screenShapes)
            item.Screen.Dispose();
        screenShapes.Clear();
        RectangleF view = new(-20, -20, Width + 40, Height + 40);
        Shape? selected = null;
        using Pen border = new(Border, Zoom >= 3 ? 1.2F : 1F);
        foreach (Shape shape in geo.Shapes)
        {
            GraphicsPath screen = (GraphicsPath)shape.World.Clone();
            screen.Transform(matrix);
            RectangleF bounds = screen.GetBounds();
            screenShapes.Add((shape, screen, bounds));
            if (!bounds.IntersectsWith(view))
                continue;
            Color fill = Land;
            if (provinceTones.TryGetValue(shape.Name, out MissionTone tone))
                fill = Dash.Mix(Land, Dash.ToneColor(tone), tone switch { MissionTone.Active => 0.22, MissionTone.Attention => 0.09, _ => 0.14 });
            if (shape.Name == hoverProvince)
                fill = Dash.Mix(fill, UiTheme.TextPrimaryDark, 0.07);
            if (shape.Name == SelectedProvince?.Name)
            {
                fill = Dash.Mix(fill, UiTheme.Cyan, 0.18);
                selected = shape;
            }
            using (SolidBrush brush = new(fill))
                g.FillPath(brush, screen);
            g.DrawPath(border, screen);
        }

        // Ayrıntılar yakınlaştıkça belirir: göller, yollar, il ve ilçe adları.
        if (Zoom >= 3)
        {
            Color water = UiTheme.IsDark ? ColorTranslator.FromHtml("#17406A") : ColorTranslator.FromHtml("#BFD8EE");
            using SolidBrush lake = new(water);
            using Pen shore = new(Dash.Mix(water, UiTheme.Cyan, 0.35));
            foreach (GraphicsPath path in geo.Lakes)
            {
                using GraphicsPath screen = (GraphicsPath)path.Clone();
                screen.Transform(matrix);
                g.FillPath(lake, screen);
                g.DrawPath(shore, screen);
            }
        }
        if (Zoom >= 5)
            foreach (var (main, line) in geo.Roads)
            {
                using Pen road = new(Dash.Alpha(UiTheme.TextSecondaryDark, main ? 110 : 55), main ? 1.6F : 1F);
                g.DrawLines(road, line.Select(ToScreen).ToArray());
            }

        if (selected != null)
        {
            GraphicsPath screen = screenShapes.First(s => s.Shape == selected).Screen;
            using Pen halo = new(Dash.Alpha(UiTheme.Cyan, 60), UiKit.Scale(5)) { LineJoin = LineJoin.Round };
            using Pen edge = new(UiTheme.Cyan, 1.8F) { LineJoin = LineJoin.Round };
            g.DrawPath(halo, screen);
            g.DrawPath(edge, screen);
        }

        if (Zoom >= 1.9)
        {
            Font font = AppFonts.Body(Zoom >= 4 ? 8.5F : 7.5F, Zoom >= 4 ? FontStyle.Bold : FontStyle.Regular);
            foreach (var (shape, _, bounds) in screenShapes)
            {
                if (shape.Province == null || !bounds.IntersectsWith(view))
                    continue;
                int width = Dash.Measure(shape.Name, font);
                if (bounds.Width < width + UiKit.Scale(10) || bounds.Height < UiKit.Scale(16))
                    continue;
                PointF at = ToScreen(World(shape.Province.Latitude, shape.Province.Longitude));
                Rectangle box = new((int)at.X - width / 2, (int)at.Y - UiKit.Scale(8), width, UiKit.Scale(16));
                BaseText(g, shape.Name, font, box, Dash.Alpha(UiTheme.TextSecondaryDark, 220), true);
            }
        }
        if (Zoom >= 7)
        {
            Font font = AppFonts.Body(8F);
            foreach (MapPlace district in ProvinceCatalog.Region.Districts)
            {
                PointF at = ToScreen(World(district.Latitude, district.Longitude));
                if (!view.Contains(at))
                    continue;
                float dot = UiKit.Scale(3);
                using (SolidBrush brush = new(UiTheme.TextSecondaryDark))
                    g.FillEllipse(brush, at.X - dot, at.Y - dot, dot * 2, dot * 2);
                BaseText(g, district.Name, font, new Rectangle((int)at.X + UiKit.Scale(6), (int)at.Y - UiKit.Scale(8), UiKit.Scale(120), UiKit.Scale(16)),
                    UiTheme.TextSecondaryDark, false);
            }
        }
    }

    // Önbellek resmine GDI+ ile yazılır (GDI yazısı 32 bit resimde bozuk görünür).
    private static void BaseText(Graphics g, string text, Font font, Rectangle box, Color color, bool centered)
    {
        using SolidBrush brush = new(color);
        using StringFormat format = new() { LineAlignment = StringAlignment.Center, Alignment = centered ? StringAlignment.Center : StringAlignment.Near,
            FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.None };
        g.DrawString(text, font, brush, RectangleF.Inflate(box, UiKit.Scale(6), 2), format);
    }

    private void BuildClusters()
    {
        clusters = new List<Cluster>();
        float radius = UiKit.Scale(34);
        foreach (Pin pin in pins.OrderBy(p => p.Rank))
        {
            PointF at = ToScreen(pin.World);
            Cluster? near = clusters.FirstOrDefault(c => Distance(c.Screen, at) < radius);
            if (near == null)
            {
                near = new Cluster { Screen = at };
                clusters.Add(near);
            }
            near.Pins.Add(pin);
        }
        foreach (Cluster cluster in clusters)
        {
            PointF p = cluster.Screen;
            float r = UiKit.Scale(cluster.Single ? 15 : 19);
            cluster.Hit = cluster.Single
                ? new RectangleF(p.X - r, p.Y - UiKit.Scale(40), r * 2, UiKit.Scale(42))
                : new RectangleF(p.X - r, p.Y - r, r * 2, r * 2);
        }
        // Öndekiler sonra çizilir: süren görevler üstte kalır.
        clusters.Reverse();
        if (tip is Cluster old)
            tip = clusters.FirstOrDefault(c => c.Pins.SequenceEqual(old.Pins)) ?? clusters.FirstOrDefault(c => c.Pins.Intersect(old.Pins).Any());
        hotCluster = null;
    }

    private static float Distance(PointF a, PointF b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // Planlanan rota: kalkıştan hedefe kesikli düz çizgi (canlı uçuş izi değildir).
    private void DrawRoutes(Graphics g)
    {
        foreach (MissionRoute route in routes)
        {
            MissionTone tone = Dash.ToneOf(route.Mission, DateTime.Now);
            Color color = Dash.ToneColor(tone);
            PointF from = ToScreen(World(route.Origin.Latitude, route.Origin.Longitude));
            PointF to = ToScreen(World(route.Destination.Latitude, route.Destination.Longitude));
            if (Distance(from, to) < UiKit.Scale(14))
                continue;
            using (Pen halo = new(Dash.Alpha(color, 40), UiKit.Scale(5)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(halo, from, to);
            using (Pen dash = new(Dash.Alpha(color, 230), UiKit.Scale(2)) { DashPattern = new[] { 2.5F, 2F }, DashCap = DashCap.Round })
                g.DrawLine(dash, from, to);
            float r = UiKit.Scale(4);
            using (SolidBrush hole = new(Sea))
                g.FillEllipse(hole, from.X - r, from.Y - r, r * 2, r * 2);
            using (Pen ring = new(color, 2F))
                g.DrawEllipse(ring, from.X - r, from.Y - r, r * 2, r * 2);
        }
    }

    private void DrawPin(Graphics g, Cluster cluster)
    {
        Pin pin = cluster.Pins[0];
        Color color = Dash.ToneColor(pin.Tone);
        bool hot = cluster == hotCluster || cluster == tip;
        PointF tipPoint = cluster.Screen;
        float r = UiKit.Scale(13) + (hot ? UiKit.Scale(2) : 0);
        PointF head = new(tipPoint.X, tipPoint.Y - UiKit.Scale(22) - (hot ? UiKit.Scale(2) : 0));

        // Süren görev: yerde genişleyen işaret halkaları.
        if (pin.Live)
            for (int i = 0; i < 2; i++)
            {
                float phase = PulseClock.Phase(2.2, i * 0.5);
                float w = UiKit.Scale(6) + phase * UiKit.Scale(26), h = w * 0.55F;
                using SolidBrush wave = new(Dash.Alpha(color, 70 * (1 - phase)));
                using Pen edge = new(Dash.Alpha(color, 200 * (1 - phase)), 1.6F);
                g.FillEllipse(wave, tipPoint.X - w, tipPoint.Y - h, w * 2, h * 2);
                g.DrawEllipse(edge, tipPoint.X - w, tipPoint.Y - h, w * 2, h * 2);
            }
        using (SolidBrush shadow = new(Color.FromArgb(90, 0, 0, 0)))
            g.FillEllipse(shadow, tipPoint.X - UiKit.Scale(6), tipPoint.Y - UiKit.Scale(2), UiKit.Scale(12), UiKit.Scale(4));

        using (GraphicsPath halo = new())
        {
            float glow = r * 2.3F;
            halo.AddEllipse(head.X - glow, head.Y - glow, glow * 2, glow * 2);
            using PathGradientBrush light = new(halo)
            {
                CenterColor = Dash.Alpha(color, hot ? 120 : 80),
                SurroundColors = new[] { Dash.Alpha(color, 0) }
            };
            g.FillPath(light, halo);
        }

        using (GraphicsPath shape = new())
        {
            shape.AddArc(head.X - r, head.Y - r, r * 2, r * 2, 135, 270);
            shape.AddLine(head.X + r * 0.707F, head.Y + r * 0.707F, tipPoint.X, tipPoint.Y - 1);
            shape.CloseFigure();
            using LinearGradientBrush fill = new(new RectangleF(head.X - r, head.Y - r, r * 2, r * 2 + UiKit.Scale(10)),
                Dash.Mix(color, Color.White, 0.2), Dash.Mix(color, Color.Black, 0.25), 90F);
            g.FillPath(fill, shape);
            using Pen rim = new(Dash.Alpha(Color.White, hot ? 230 : 170), 1.4F);
            g.DrawPath(rim, shape);
        }
        float inner = r * 0.7F;
        using (SolidBrush core = new(Dash.Mix(color, UiTheme.IsDark ? UiTheme.Workspace : Color.Black, 0.55)))
            g.FillEllipse(core, head.X - inner, head.Y - inner, inner * 2, inner * 2);
        int glyph = (int)(inner * 1.45F);
        g.DrawImage(Dash.Glyph(AppIcons.DroneLine, Color.White, glyph), head.X - glyph / 2F, head.Y - glyph / 2F, glyph, glyph);

        int count = pin.Group.Missions.Count;
        if (count > 1)
        {
            float b = UiKit.Scale(8);
            PointF at = new(head.X + r * 0.75F, head.Y - r * 0.75F);
            using (SolidBrush badge = new(UiTheme.SurfaceDark))
                g.FillEllipse(badge, at.X - b, at.Y - b, b * 2, b * 2);
            using (Pen ring = new(color, 1.5F))
                g.DrawEllipse(ring, at.X - b, at.Y - b, b * 2, b * 2);
            Dash.Text(g, count.ToString(), AppFonts.Body(7F, FontStyle.Bold), Rectangle.Round(new RectangleF(at.X - b, at.Y - b, b * 2, b * 2)),
                UiTheme.TextPrimaryDark, TextFormatFlags.HorizontalCenter);
        }
    }

    // Birbirine yakın görevler tek, numaralı rozet olur; tıklayınca o bölgeye yakınlaşılır.
    private void DrawCluster(Graphics g, Cluster cluster)
    {
        PointF p = cluster.Screen;
        bool hot = cluster == hotCluster;
        float r = UiKit.Scale(17) + Math.Min(cluster.Count, 12) * 0.5F + (hot ? UiKit.Scale(2) : 0);
        Color main = cluster.Live ? Dash.Active : cluster.Pins.Any(x => x.Tone == MissionTone.Attention) ? Dash.Attention : Dash.Planned;
        if (cluster.Live)
        {
            float phase = PulseClock.Phase(2.2);
            float wave = r + phase * UiKit.Scale(14);
            using Pen ring = new(Dash.Alpha(main, 180 * (1 - phase)), 2F);
            g.DrawEllipse(ring, p.X - wave, p.Y - wave, wave * 2, wave * 2);
        }
        using (SolidBrush outer = new(Dash.Alpha(main, hot ? 70 : 45)))
            g.FillEllipse(outer, p.X - r - UiKit.Scale(5), p.Y - r - UiKit.Scale(5), (r + UiKit.Scale(5)) * 2, (r + UiKit.Scale(5)) * 2);
        using (LinearGradientBrush fill = new(new RectangleF(p.X - r, p.Y - r, r * 2, r * 2),
                   Dash.Mix(main, Color.White, 0.15), Dash.Mix(main, UiTheme.Blue600, 0.45), 60F))
            g.FillEllipse(fill, p.X - r, p.Y - r, r * 2, r * 2);
        using (Pen rim = new(Dash.Alpha(Color.White, 190), 1.5F))
            g.DrawEllipse(rim, p.X - r, p.Y - r, r * 2, r * 2);
        Dash.Text(g, cluster.Count.ToString(), AppFonts.Heading(11F), Rectangle.Round(new RectangleF(p.X - r, p.Y - r, r * 2, r * 2)),
            Color.White, TextFormatFlags.HorizontalCenter);
    }

    // Yakın görünümde görev adı küçük bir etiketle yazılır; çakışan etiket gizlenir.
    private void DrawChips(Graphics g)
    {
        chips.Clear();
        if (Zoom < 4.5F)
            return;
        Font font = AppFonts.Body(8F, FontStyle.Bold);
        List<RectangleF> taken = clusters.Select(c => c.Hit).ToList();
        taken.AddRange(chrome.Select(c => (RectangleF)c.Box));
        foreach (Cluster cluster in clusters.Where(c => c.Single).Reverse())
        {
            Pin pin = cluster.Pins[0];
            string text = pin.Group.Missions.Count == 1 ? pin.Group.Missions[0].Name : $"{pin.Group.Place.Name} · {pin.Group.Missions.Count} görev";
            int width = Math.Min(UiKit.Scale(190), Dash.Measure(text, font) + UiKit.Scale(16));
            RectangleF box = new(cluster.Screen.X + UiKit.Scale(17), cluster.Screen.Y - UiKit.Scale(33), width, UiKit.Scale(22));
            if (taken.Any(t => t.IntersectsWith(box) && t != cluster.Hit) || !ClientRectangle.Contains(Rectangle.Round(box)))
                continue;
            taken.Add(box);
            chips.Add((box, text));
            Color color = Dash.ToneColor(pin.Tone);
            using (GraphicsPath pill = Dash.Round(box, UiKit.Scale(6)))
            using (SolidBrush fill = new(Dash.Alpha(UiTheme.SurfaceDark, 225)))
            using (Pen edge = new(Dash.Alpha(color, 150)))
            {
                g.FillPath(fill, pill);
                g.DrawPath(edge, pill);
            }
            Dash.Text(g, text, font, Rectangle.Round(RectangleF.Inflate(box, -UiKit.Scale(8), 0)), UiTheme.TextPrimaryDark);
        }
    }

    // ---- Harita üstü düğmeler ----
    private const string AllProvinces = "Tüm İller (Türkiye)";

    private void LayoutChrome()
    {
        chrome.Clear();
        int pad = UiKit.Scale(12), h = UiKit.Scale(30), gap = UiKit.Scale(8);
        Font font = AppFonts.Body(8.5F, FontStyle.Bold);
        string full = Fullscreen ? "Küçült" : "Tam Ekran";
        int fullWidth = Dash.Measure(full, font) + UiKit.Scale(40);
        Rectangle fullBox = new(Width - pad - fullWidth, pad, fullWidth, h);
        chrome.Add(("full", fullBox));

        // Genişlik seçimle değişmez; yanındaki il düğmeleri yerinde kalır.
        int dropWidth = Math.Max(Dash.Measure(AllProvinces, font), Dash.Measure(SelectedProvince?.Name ?? "", font)) + UiKit.Scale(46);
        Rectangle drop = new(pad, pad, dropWidth, h);
        chrome.Add(("menu", drop));
        int x = drop.Right + gap, limit = fullBox.Left - gap;
        int shown = 0;
        foreach (var (province, _) in activeProvinces)
        {
            int width = Dash.Measure(province.Name, font) + UiKit.Scale(38);
            int reserve = shown < activeProvinces.Count - 1 ? UiKit.Scale(46) : 0;
            if (x + width + reserve > limit || shown >= 4)
                break;
            chrome.Add(("pill:" + province.Name, new Rectangle(x, pad, width, h)));
            x += width + gap;
            shown++;
        }
        if (shown < activeProvinces.Count && x + UiKit.Scale(40) <= limit)
            chrome.Add(("more", new Rectangle(x, pad, UiKit.Scale(40), h)));

        int size = UiKit.Scale(32), column = Width - pad - size, top = pad + h + UiKit.Scale(14);
        chrome.Add(("zin", new Rectangle(column, top, size, size)));
        chrome.Add(("zout", new Rectangle(column, top + size, size, size)));
        chrome.Add(("reset", new Rectangle(column, top + size * 2 + gap, size, size)));
        chrome.Add(("fit", new Rectangle(column, top + size * 3 + gap * 2, size, size)));
    }

    private void DrawChrome(Graphics g)
    {
        LayoutChrome();
        Font font = AppFonts.Body(8.5F, FontStyle.Bold);
        foreach (var (id, box) in chrome)
        {
            bool hot = chromeHot == id, down = chromePressed == id;
            switch (id)
            {
                case "menu":
                    DrawBox(g, box, hot, down, SelectedProvince != null);
                    Dash.Text(g, SelectedProvince?.Name ?? AllProvinces, font,
                        new Rectangle(box.X + UiKit.Scale(12), box.Y, box.Width - UiKit.Scale(34), box.Height), UiTheme.TextPrimaryDark);
                    Chevron(g, new PointF(box.Right - UiKit.Scale(16), box.Y + box.Height / 2F), UiTheme.TextSecondaryDark);
                    break;
                case "more":
                    DrawBox(g, box, hot, down, false);
                    Dash.Text(g, $"+{activeProvinces.Count - chrome.Count(c => c.Id.StartsWith("pill:"))}", font, box,
                        UiTheme.TextSecondaryDark, TextFormatFlags.HorizontalCenter);
                    break;
                case "full":
                    DrawBox(g, box, hot, down, false);
                    DrawFullscreenIcon(g, new RectangleF(box.X + UiKit.Scale(11), box.Y + (box.Height - UiKit.Scale(12)) / 2F, UiKit.Scale(12), UiKit.Scale(12)), Fullscreen);
                    Dash.Text(g, Fullscreen ? "Küçült" : "Tam Ekran", font,
                        new Rectangle(box.X + UiKit.Scale(30), box.Y, box.Width - UiKit.Scale(36), box.Height), UiTheme.TextPrimaryDark);
                    break;
                case "zin":
                case "zout":
                case "reset":
                case "fit":
                    DrawTool(g, id, box, hot, down);
                    break;
                default:
                    if (id.StartsWith("pill:"))
                    {
                        string name = id[5..];
                        bool on = SelectedProvince?.Name == name;
                        DrawBox(g, box, hot, down, on);
                        Rectangle check = new(box.X + UiKit.Scale(10), box.Y + (box.Height - UiKit.Scale(14)) / 2, UiKit.Scale(14), UiKit.Scale(14));
                        using (GraphicsPath square = Dash.Round(check, UiKit.Scale(3)))
                        {
                            using SolidBrush fill = new(on ? UiTheme.Cyan : Color.Transparent);
                            using Pen edge = new(on ? UiTheme.Cyan : UiTheme.TextSecondaryDark, 1.4F);
                            g.FillPath(fill, square);
                            g.DrawPath(edge, square);
                        }
                        if (on)
                        {
                            using Pen tick = new(UiTheme.Workspace, 1.8F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                            g.DrawLines(tick, new[]
                            {
                                new PointF(check.X + check.Width * 0.24F, check.Y + check.Height * 0.52F),
                                new PointF(check.X + check.Width * 0.43F, check.Y + check.Height * 0.72F),
                                new PointF(check.X + check.Width * 0.78F, check.Y + check.Height * 0.3F)
                            });
                        }
                        Dash.Text(g, name, font, new Rectangle(check.Right + UiKit.Scale(8), box.Y, box.Right - check.Right - UiKit.Scale(12), box.Height),
                            on ? UiTheme.TextPrimaryDark : UiTheme.TextSecondaryDark);
                    }
                    break;
            }
        }

        // Sağdaki araç düğmelerinin kısa açıklaması.
        string? hint = chromeHot switch
        {
            "zin" => "Yakınlaştır",
            "zout" => "Uzaklaştır",
            "reset" => "Türkiye'nin tamamı",
            "fit" => "Görevlere sığdır",
            _ => null
        };
        if (hint != null && chrome.FirstOrDefault(c => c.Id == chromeHot).Box is Rectangle anchor && anchor.Width > 0)
        {
            Font small = AppFonts.Body(8F);
            int width = Dash.Measure(hint, small) + UiKit.Scale(16);
            Rectangle label = new(anchor.X - width - UiKit.Scale(8), anchor.Y + (anchor.Height - UiKit.Scale(24)) / 2, width, UiKit.Scale(24));
            using (GraphicsPath pill = Dash.Round(label, UiKit.Scale(6)))
            using (SolidBrush fill = new(Dash.Alpha(UiTheme.SurfaceDarkElevated, 240)))
            using (Pen edge = new(UiTheme.BorderDark))
            {
                g.FillPath(fill, pill);
                g.DrawPath(edge, pill);
            }
            Dash.Text(g, hint, small, label, UiTheme.TextPrimaryDark, TextFormatFlags.HorizontalCenter);
        }
        DrawLegend(g);
    }

    private static void DrawBox(Graphics g, Rectangle box, bool hot, bool down, bool active)
    {
        using GraphicsPath path = Dash.Round(box, UiKit.Scale(7));
        Color fill = Dash.Mix(UiTheme.SurfaceDark, UiTheme.Cyan, active ? 0.16 : hot ? 0.08 : 0);
        if (down)
            fill = Dash.Mix(fill, Color.Black, 0.15);
        using SolidBrush brush = new(Dash.Alpha(fill, 235));
        using Pen edge = new(active ? Dash.Alpha(UiTheme.Cyan, 200) : hot ? Dash.Alpha(UiTheme.Cyan, 140) : UiTheme.BorderDark);
        g.FillPath(brush, path);
        g.DrawPath(edge, path);
    }

    private static void Chevron(Graphics g, PointF at, Color color)
    {
        float s = UiKit.Scale(4);
        using Pen pen = new(color, 1.6F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(pen, new[] { new PointF(at.X - s, at.Y - s / 2), new PointF(at.X, at.Y + s / 2), new PointF(at.X + s, at.Y - s / 2) });
    }

    private static void DrawFullscreenIcon(Graphics g, RectangleF r, bool shrink)
    {
        using Pen pen = new(UiTheme.Cyan, 1.6F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float k = r.Width * 0.38F;
        PointF[] corners = { new(r.Left, r.Top), new(r.Right, r.Top), new(r.Right, r.Bottom), new(r.Left, r.Bottom) };
        for (int i = 0; i < 4; i++)
        {
            PointF c = corners[i];
            float dx = i is 0 or 3 ? 1 : -1, dy = i is 0 or 1 ? 1 : -1;
            if (shrink)
            {
                PointF inner = new(c.X + dx * k, c.Y + dy * k);
                g.DrawLine(pen, inner.X, inner.Y, inner.X - dx * k, inner.Y);
                g.DrawLine(pen, inner.X, inner.Y, inner.X, inner.Y - dy * k);
            }
            else
            {
                g.DrawLine(pen, c.X, c.Y, c.X + dx * k, c.Y);
                g.DrawLine(pen, c.X, c.Y, c.X, c.Y + dy * k);
            }
        }
    }

    private void DrawTool(Graphics g, string id, Rectangle box, bool hot, bool down)
    {
        // Yakınlaştır/uzaklaştır tek kapsül, diğerleri ayrı yuvarlak kare.
        if (id is "zin" or "zout")
        {
            if (id == "zin")
            {
                Rectangle both = new(box.X, box.Y, box.Width, box.Height * 2);
                DrawBox(g, both, false, false, false);
                using Pen divider = new(UiTheme.BorderDark);
                g.DrawLine(divider, both.X + UiKit.Scale(7), box.Bottom, both.Right - UiKit.Scale(7), box.Bottom);
            }
            if (hot || down)
            {
                using GraphicsPath glow = Dash.Round(Rectangle.Inflate(box, -3, -3), UiKit.Scale(5));
                using SolidBrush fill = new(Dash.Alpha(UiTheme.Cyan, down ? 70 : 40));
                g.FillPath(fill, glow);
            }
        }
        else
            DrawBox(g, box, hot, down, false);

        Color ink = hot ? UiTheme.Cyan : UiTheme.TextPrimaryDark;
        using Pen pen = new(ink, 1.7F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = box.X + box.Width / 2F, cy = box.Y + box.Height / 2F, s = UiKit.Scale(6);
        switch (id)
        {
            case "zin":
                g.DrawLine(pen, cx - s, cy, cx + s, cy);
                g.DrawLine(pen, cx, cy - s, cx, cy + s);
                break;
            case "zout":
                g.DrawLine(pen, cx - s, cy, cx + s, cy);
                break;
            case "reset":
                g.DrawEllipse(pen, cx - s, cy - s, s * 2, s * 2);
                using (SolidBrush dot = new(ink))
                    g.FillEllipse(dot, cx - 2, cy - 2, 4, 4);
                g.DrawLine(pen, cx, cy - s - 3, cx, cy - s + 1);
                g.DrawLine(pen, cx, cy + s - 1, cx, cy + s + 3);
                g.DrawLine(pen, cx - s - 3, cy, cx - s + 1, cy);
                g.DrawLine(pen, cx + s - 1, cy, cx + s + 3, cy);
                break;
            case "fit":
                float k = s * 0.6F;
                foreach (var (x, y, dx, dy) in new[] { (cx - s, cy - s, 1, 1), (cx + s, cy - s, -1, 1), (cx + s, cy + s, -1, -1), (cx - s, cy + s, 1, -1) })
                {
                    g.DrawLine(pen, x, y, x + dx * k, y);
                    g.DrawLine(pen, x, y, x, y + dy * k);
                }
                using (SolidBrush dot = new(ink))
                    g.FillRectangle(dot, cx - 2, cy - 2, 4, 4);
                break;
        }
    }

    // Sol altta renk açıklaması ve dürüstlük notu.
    private void DrawLegend(Graphics g)
    {
        Font font = AppFonts.Body(8F), bold = AppFonts.Body(8F, FontStyle.Bold);
        int pad = UiKit.Scale(12), h = UiKit.Scale(26);
        // Açıklama haritadaki renklerden oluşur; görev yoksa üç temel durum gösterilir.
        List<MissionTone> tones = pins.Select(p => p.Tone).Distinct().OrderBy(Rank).ToList();
        if (tones.Count == 0)
            tones = new() { MissionTone.Planned, MissionTone.Active, MissionTone.Attention };
        var entries = tones.Select(t => (Text: Dash.ToneText(t), Color: Dash.ToneColor(t))).ToList();
        string note = "Konumlar il / ilçe merkezidir · canlı GPS değildir";
        if (unplaced > 0)
            note += $" · {unplaced} görevin yeri belirlenemedi";
        int width = UiKit.Scale(14) + entries.Sum(x => Dash.Measure(x.Text, bold) + UiKit.Scale(26));
        if (routes.Count > 0)
            width += Dash.Measure("Planlanan rota", bold) + UiKit.Scale(40);
        int noteWidth = Dash.Measure(note, font) + UiKit.Scale(24);
        int boxWidth = Math.Min(Math.Max(width, noteWidth), Width - pad * 2 - UiKit.Scale(140));
        if (boxWidth < UiKit.Scale(160))
            return;
        Rectangle box = new(pad, Height - pad - h * 2 + UiKit.Scale(4), boxWidth, h * 2 - UiKit.Scale(4));
        using (GraphicsPath path = Dash.Round(box, UiKit.Scale(8)))
        using (SolidBrush fill = new(Dash.Alpha(UiTheme.SurfaceDark, 228)))
        using (Pen edge = new(UiTheme.BorderDark))
        {
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
        }
        int x = box.X + UiKit.Scale(12), y = box.Y + UiKit.Scale(2);
        foreach (var (text, color) in entries)
        {
            float d = UiKit.Scale(8);
            using (SolidBrush brush = new(color))
                g.FillEllipse(brush, x, y + (h - d) / 2F, d, d);
            int w = Dash.Measure(text, bold);
            Dash.Text(g, text, bold, new Rectangle(x + UiKit.Scale(13), y, w + 4, h), UiTheme.TextPrimaryDark);
            x += w + UiKit.Scale(26);
        }
        if (routes.Count > 0 && x + UiKit.Scale(30) < box.Right)
        {
            using Pen dash = new(UiTheme.TextSecondaryDark, UiKit.Scale(2)) { DashPattern = new[] { 2.5F, 2F } };
            g.DrawLine(dash, x, y + h / 2F, x + UiKit.Scale(20), y + h / 2F);
            Dash.Text(g, "Planlanan rota", bold, new Rectangle(x + UiKit.Scale(26), y, box.Right - x - UiKit.Scale(30), h), UiTheme.TextSecondaryDark);
        }
        Dash.Text(g, note, font, new Rectangle(box.X + UiKit.Scale(12), y + h - UiKit.Scale(6), box.Width - UiKit.Scale(20), h),
            UiTheme.TextSecondaryDark);

        // Görev yoksa ortada sade bir bilgi.
        if (pins.Count == 0)
        {
            string empty = missions.Count == 0 ? "Henüz görev kaydı yok" : "Bu süzgece uyan görev haritada yok";
            int w = Dash.Measure(empty, bold) + UiKit.Scale(28);
            Rectangle chip = new((Width - w) / 2, UiKit.Scale(56), w, UiKit.Scale(28));
            using GraphicsPath path = Dash.Round(chip, UiKit.Scale(14));
            using SolidBrush fill = new(Dash.Alpha(UiTheme.SurfaceDark, 235));
            using Pen edge = new(Dash.Alpha(UiTheme.Cyan, 110));
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
            Dash.Text(g, empty, bold, chip, UiTheme.TextSecondaryDark, TextFormatFlags.HorizontalCenter);
        }
        int creditRight = Width - UiKit.Scale(58);
        Dash.Text(g, "© OpenStreetMap · Natural Earth", AppFonts.Body(7F),
            new Rectangle(creditRight - UiKit.Scale(180), Height - UiKit.Scale(20), UiKit.Scale(180), UiKit.Scale(16)),
            Dash.Alpha(UiTheme.TextSecondaryDark, 170), TextFormatFlags.Right);
    }

    // İmlecin altındaki il adı (görev ipucu açık değilken).
    private void DrawProvinceHint(Graphics g)
    {
        if (hoverProvince == null || hotCluster != null || tip != null || dragging || chromeHot != null || mouse.X < 0)
            return;
        int count = activeProvinces.FirstOrDefault(p => p.Province.Name == hoverProvince).Count;
        string text = count > 0 ? $"{hoverProvince} · {count} görev" : hoverProvince;
        Font font = AppFonts.Body(8F, FontStyle.Bold);
        int width = Dash.Measure(text, font) + UiKit.Scale(18);
        Rectangle box = new(Math.Min(mouse.X + UiKit.Scale(14), Width - width - 4), Math.Max(4, mouse.Y - UiKit.Scale(30)), width, UiKit.Scale(24));
        using GraphicsPath path = Dash.Round(box, UiKit.Scale(6));
        using SolidBrush fill = new(Dash.Alpha(UiTheme.SurfaceDarkElevated, 235));
        using Pen edge = new(UiTheme.BorderDark);
        g.FillPath(fill, path);
        g.DrawPath(edge, path);
        Dash.Text(g, text, font, box, UiTheme.TextPrimaryDark, TextFormatFlags.HorizontalCenter);
    }

    // ---- Görev ipucu kartı ----
    private void DrawTip(Graphics g)
    {
        tipLinks.Clear();
        if (tip == null || tipAlpha <= 0.02F)
        {
            tipBox = RectangleF.Empty;
            return;
        }
        DateTime now = DateTime.Now;
        List<Mission> list = tip.Pins.SelectMany(p => p.Group.Missions)
            .OrderBy(m => Rank(Dash.ToneOf(m, now))).ThenBy(m => m.PlannedStartDate).ToList();
        Font head = AppFonts.Body(9F, FontStyle.Bold), label = AppFonts.Body(8F), value = AppFonts.Body(8F, FontStyle.Bold);
        int pad = UiKit.Scale(14), line = UiKit.Scale(20), width = UiKit.Scale(300);
        List<(string Label, string Value, Color? Color)> rows = new();
        string title;
        Mission lead = list[0];
        if (list.Count == 1)
        {
            title = "GÖREV: " + lead.Name;
            rows.Add(("İHA", lead.Drone?.DisplayName ?? "Atanmadı", null));
            if (lead.Drone != null)
                rows.Add(("Batarya", $"{Dash.Percent(Math.Round(lead.Drone.BatteryLevel))} (son kayıt)", StatusStyle.ColorOf(StatusStyle.BatteryKind(lead.Drone.BatteryLevel))));
            rows.Add(("Durum", Dash.StatusText(lead.Status), Dash.StatusColor(lead.Status)));
            rows.Add(("Plan", $"{lead.PlannedStartDate:dd.MM HH:mm} – {lead.PlannedEndDate:dd.MM HH:mm}", null));
            rows.Add(("Konum", tip.Pins[0].Group.Place.Path, null));
            if (Dash.AttentionReason(lead, now) is string reason)
                rows.Add(("Dikkat", reason, Dash.Attention));
        }
        else
        {
            bool samePlace = tip.Single;
            title = samePlace ? $"{tip.Pins[0].Group.Place.Name} · {list.Count} görev" : $"{list.Count} görev · {tip.Pins.Select(p => p.Group.Place.Province.Name).Distinct().Count()} il";
        }

        int listRows = list.Count == 1 ? 0 : Math.Min(4, list.Count);
        int height = pad + UiKit.Scale(22) + rows.Count * line + listRows * UiKit.Scale(26) + (list.Count > 4 ? UiKit.Scale(18) : 0) + UiKit.Scale(42);
        PointF anchor = tip.Single ? new PointF(tip.Screen.X, tip.Screen.Y - UiKit.Scale(22)) : tip.Screen;
        float x = anchor.X + UiKit.Scale(24), y = anchor.Y - height / 2F;
        if (x + width > Width - UiKit.Scale(56))
            x = anchor.X - UiKit.Scale(24) - width;
        x = Math.Clamp(x, 6, Math.Max(6, Width - width - 6));
        y = Math.Clamp(y, UiKit.Scale(48), Math.Max(UiKit.Scale(48), Height - height - 6));
        tipBox = new RectangleF(x, y, width, height);
        int alpha = (int)(255 * tipAlpha);

        for (int i = 1; i <= 4; i++)
        {
            using GraphicsPath shade = Dash.Round(new RectangleF(x, y + i * 2, width, height), UiKit.Scale(12));
            using SolidBrush brush = new(Color.FromArgb((int)(26 * tipAlpha / i), Color.Black));
            g.FillPath(brush, shade);
        }
        Color accent = Dash.ToneColor(Dash.ToneOf(lead, now));
        using (GraphicsPath path = Dash.Round(tipBox, UiKit.Scale(12)))
        {
            using SolidBrush fill = new(Dash.Alpha(Dash.Mix(UiTheme.SurfaceDarkElevated, UiTheme.Workspace, 0.35), 254 * tipAlpha));
            using Pen edge = new(Dash.Alpha(UiTheme.Cyan, 130 * tipAlpha));
            g.FillPath(fill, path);
            using (LinearGradientBrush sheen = new(Rectangle.Round(tipBox), Dash.Alpha(Color.White, 14 * tipAlpha), Color.FromArgb(0, Color.White), 90F))
                g.FillPath(sheen, path);
            g.DrawPath(edge, path);
        }
        using (SolidBrush bar = new(Dash.Alpha(accent, alpha)))
            g.FillRectangle(bar, x, y + UiKit.Scale(14), UiKit.Scale(3), UiKit.Scale(18));

        float top = y + pad - UiKit.Scale(2);
        Dash.Text(g, title, head, new Rectangle((int)x + pad, (int)top, width - pad * 2, UiKit.Scale(22)), Dash.Alpha(UiTheme.TextPrimaryDark, alpha));
        top += UiKit.Scale(24);
        int labelWidth = UiKit.Scale(62);
        foreach (var (name, text, color) in rows)
        {
            Dash.Text(g, name, label, new Rectangle((int)x + pad, (int)top, labelWidth, line), Dash.Alpha(UiTheme.TextSecondaryDark, alpha));
            int vx = (int)x + pad + labelWidth;
            if (color is Color dot)
            {
                float d = UiKit.Scale(7);
                using SolidBrush brush = new(Dash.Alpha(dot, alpha));
                g.FillEllipse(brush, vx, top + (line - d) / 2, d, d);
                vx += UiKit.Scale(12);
            }
            Dash.Text(g, text, value, new Rectangle(vx, (int)top, (int)(x + width) - pad - vx, line), Dash.Alpha(UiTheme.TextPrimaryDark, alpha));
            top += line;
        }
        for (int i = 0; i < listRows; i++)
        {
            Mission mission = list[i];
            RectangleF row = new(x + pad - UiKit.Scale(6), top, width - pad * 2 + UiKit.Scale(12), UiKit.Scale(26));
            int index = tipLinks.Count;
            int id = mission.Id;
            tipLinks.Add(new Link(row, () => MissionOpened?.Invoke(id)));
            if (tipHot == index)
            {
                using GraphicsPath back = Dash.Round(row, UiKit.Scale(6));
                using SolidBrush fill = new(Dash.Alpha(UiTheme.Cyan, 34 * tipAlpha));
                g.FillPath(fill, back);
            }
            Color color = Dash.ToneColor(Dash.ToneOf(mission, now));
            float d = UiKit.Scale(7);
            using (SolidBrush brush = new(Dash.Alpha(color, alpha)))
                g.FillEllipse(brush, row.X + UiKit.Scale(6), row.Y + (row.Height - d) / 2, d, d);
            string status = Dash.ToneText(Dash.ToneOf(mission, now));
            int statusWidth = Dash.Measure(status, label) + 4;
            Dash.Text(g, mission.Name, value, new Rectangle((int)row.X + UiKit.Scale(20), (int)row.Y, (int)row.Width - statusWidth - UiKit.Scale(28), (int)row.Height),
                Dash.Alpha(UiTheme.TextPrimaryDark, alpha));
            Dash.Text(g, status, label, new Rectangle((int)row.Right - statusWidth - UiKit.Scale(6), (int)row.Y, statusWidth, (int)row.Height),
                Dash.Alpha(color, alpha), TextFormatFlags.Right);
            top += UiKit.Scale(26);
        }
        if (list.Count > 4)
        {
            Dash.Text(g, $"+{list.Count - 4} görev daha", label, new Rectangle((int)x + pad, (int)top, width - pad * 2, UiKit.Scale(18)),
                Dash.Alpha(UiTheme.TextSecondaryDark, alpha));
            top += UiKit.Scale(18);
        }

        // Alt bağlantı: tek görevde ayrıntı, çok yerli kümede yakınlaştırma.
        bool zoomLink = !tip.Single;
        string action = zoomLink ? "Bölgeye Yakınlaş" : "Detayları Gör";
        Font linkFont = AppFonts.Body(8.5F, FontStyle.Bold);
        int linkWidth = Dash.Measure(action, linkFont) + UiKit.Scale(40);
        RectangleF link = new(x + pad, y + height - UiKit.Scale(38), linkWidth, UiKit.Scale(28));
        int linkIndex = tipLinks.Count;
        Cluster target = tip;
        tipLinks.Add(new Link(link, zoomLink ? () => ZoomToCluster(target) : () => MissionOpened?.Invoke(lead.Id)));
        bool linkHot = tipHot == linkIndex;
        using (GraphicsPath pill = Dash.Round(link, UiKit.Scale(7)))
        {
            using SolidBrush fill = new(Dash.Alpha(linkHot ? UiTheme.Cyan : Dash.Mix(UiTheme.SurfaceDark, UiTheme.Cyan, 0.14), alpha));
            using Pen edge = new(Dash.Alpha(UiTheme.Cyan, (linkHot ? 255 : 150) * tipAlpha));
            g.FillPath(fill, pill);
            g.DrawPath(edge, pill);
        }
        Color ink = linkHot ? UiTheme.Workspace : UiTheme.TextPrimaryDark;
        Dash.Text(g, action, linkFont, new Rectangle((int)link.X + UiKit.Scale(12), (int)link.Y, linkWidth - UiKit.Scale(30), (int)link.Height), Dash.Alpha(ink, alpha));
        float ax = link.Right - UiKit.Scale(16) + (linkHot ? UiKit.Scale(2) : 0), ay = link.Y + link.Height / 2;
        using (Pen arrow = new(Dash.Alpha(ink, alpha), 1.6F) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(arrow, ax - UiKit.Scale(7), ay, ax, ay);
            g.DrawLines(arrow, new[] { new PointF(ax - (UiKit.Scale(7) / 2F), ay - (UiKit.Scale(7) / 2F)), new PointF(ax, ay), new PointF(ax - (UiKit.Scale(7) / 2F), ay + (UiKit.Scale(7) / 2F)) });
        }
    }

    private void ZoomToCluster(Cluster cluster)
    {
        tip = null;
        tipPinned = false;
        float minX = cluster.Pins.Min(p => p.World.X), maxX = cluster.Pins.Max(p => p.World.X);
        float minY = cluster.Pins.Min(p => p.World.Y), maxY = cluster.Pins.Max(p => p.World.Y);
        RectangleF area = RectangleF.FromLTRB(minX, minY, maxX, maxY);
        // Aynı ildeki görevler o ilin sınırına sığdırılır.
        var provinces = cluster.Pins.Select(p => p.Group.Place.Province.Name).Distinct().ToList();
        if (provinces.Count == 1 && Atlas.Value.Shapes.FirstOrDefault(s => s.Name == provinces[0]) is Shape shape)
            area = RectangleF.Union(area, shape.Bounds);
        float spread = Math.Max(0.15F, Math.Max(area.Width, area.Height) * 0.2F);
        userMoved = true;
        FlyTo(RectangleF.Inflate(area, spread, spread), 0);
        // Hâlâ aynı noktadaysa (aynı ilçe) yeterince yakınlaşılır.
        if (goalScale < scale * 1.6F)
        {
            goalScale = Math.Min(scale * 2.5F, FitCountry * 60);
            Kick();
        }
    }

    // ---- Fare ----
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs handled)
            handled.Handled = true;
        float notches = e.Delta / 120F;
        ZoomBy((float)Math.Pow(1.45, notches), e.Location);
        base.OnMouseWheel(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Fullscreen && !Focused)
            Focus();
        if (e.Button == MouseButtons.Left)
        {
            chromePressed = ChromeAt(e.Location);
            if (chromePressed == null && TipLinkAt(e.Location) < 0 && !tipBox.Contains(e.Location))
            {
                dragging = true;
                dragMoved = false;
                dragStart = e.Location;
                dragCenter = center;
                Cursor = Hands.Closed;
            }
            Invalidate();
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        mouse = e.Location;
        if (dragging)
        {
            int dx = e.X - dragStart.X, dy = e.Y - dragStart.Y;
            if (!dragMoved && Math.Abs(dx) + Math.Abs(dy) > UiKit.Scale(4))
            {
                dragMoved = true;
                tip = null;
                tipPinned = false;
            }
            if (dragMoved)
            {
                flying = false;
                userMoved = true;
                center = new PointF(dragCenter.X - dx / scale, dragCenter.Y - dy / scale);
                Invalidate();
            }
            base.OnMouseMove(e);
            return;
        }

        string? hotChrome = ChromeAt(e.Location);
        int link = TipLinkAt(e.Location);
        bool overTip = tipBox.Contains(e.Location);
        Cluster? cluster = hotChrome == null && !overTip ? clusters.LastOrDefault(c => c.Hit.Contains(e.Location)) : null;
        string? province = hotChrome == null && cluster == null && !overTip ? ProvinceAt(e.Location) : null;

        if (hotChrome != chromeHot || link != tipHot || cluster != hotCluster || province != hoverProvince)
        {
            chromeHot = hotChrome;
            tipHot = link;
            hotCluster = cluster;
            hoverProvince = province;
            Invalidate();
        }
        if (!tipPinned)
        {
            if (cluster != null)
            {
                if (tip != cluster)
                {
                    tip = cluster;
                    tipAlpha = Math.Min(tipAlpha, 0.3F);
                }
                tipHideAt = 0;
                Kick();
            }
            else if (tip != null && !overTip && tipHideAt == 0)
            {
                tipHideAt = Environment.TickCount64 + 260;
                Kick();
            }
            else if (overTip)
                tipHideAt = 0;
        }
        Cursor = hotChrome != null || link >= 0 || cluster != null ? Cursors.Hand : overTip ? Cursors.Default : Hands.Open;
        Invalidate(new Rectangle(mouse.X - UiKit.Scale(260), mouse.Y - UiKit.Scale(60), UiKit.Scale(520), UiKit.Scale(120)));
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        mouse = new Point(-1, -1);
        chromeHot = null;
        hotCluster = null;
        hoverProvince = null;
        tipHot = -1;
        if (!tipPinned && tip != null)
        {
            tipHideAt = Environment.TickCount64 + 200;
            Kick();
        }
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool wasDrag = dragging && dragMoved;
        dragging = false;
        string? pressed = chromePressed;
        chromePressed = null;
        if (e.Button != MouseButtons.Left)
        {
            base.OnMouseUp(e);
            return;
        }
        if (!wasDrag)
        {
            string? chromeId = ChromeAt(e.Location);
            int link = TipLinkAt(e.Location);
            if (chromeId != null && chromeId == pressed)
                RunChrome(chromeId);
            else if (link >= 0)
                tipLinks[link].Act();
            else if (!tipBox.Contains(e.Location))
            {
                Cluster? cluster = clusters.LastOrDefault(c => c.Hit.Contains(e.Location));
                if (cluster != null && !cluster.Single)
                    ZoomToCluster(cluster);
                else if (cluster != null)
                {
                    tip = cluster;
                    tipPinned = true;
                    tipHideAt = 0;
                    Kick();
                }
                else
                {
                    bool hadTip = tipPinned;
                    tipPinned = false;
                    tip = null;
                    string? name = ProvinceAt(e.Location);
                    if (!hadTip)
                    {
                        Province? province = name == null ? null : ProvinceCatalog.All.FirstOrDefault(p => p.Name == name);
                        if (province != null)
                            SelectProvince(SelectedProvince?.Name == province.Name ? null : province, zoom: false);
                    }
                }
            }
        }
        Cursor = Hands.Open;
        Invalidate();
        base.OnMouseUp(e);
    }

    private void RunChrome(string id)
    {
        switch (id)
        {
            case "full":
                FullscreenToggled?.Invoke();
                break;
            case "zin":
                ZoomBy(1.6F);
                break;
            case "zout":
                ZoomBy(1 / 1.6F);
                break;
            case "reset":
                SelectProvince(null, zoom: false);
                ResetView();
                break;
            case "fit":
                FitMissions();
                break;
            case "menu":
            case "more":
                ShowProvinceMenu(chrome.First(c => c.Id == "menu").Box);
                break;
            default:
                if (id.StartsWith("pill:"))
                {
                    string name = id[5..];
                    Province? province = ProvinceCatalog.All.FirstOrDefault(p => p.Name == name);
                    SelectProvince(SelectedProvince?.Name == name ? null : province);
                    if (SelectedProvince == null)
                        ResetView();
                }
                break;
        }
    }

    private string? ChromeAt(Point point)
    {
        foreach (var (id, box) in chrome)
            if (box.Contains(point))
                return id;
        return null;
    }

    private int TipLinkAt(Point point) => tip == null ? -1 : tipLinks.FindIndex(l => l.Box.Contains(point));

    private string? ProvinceAt(Point point)
    {
        foreach (var (shape, screen, bounds) in screenShapes)
            if (bounds.Contains(point) && screen.IsVisible(point))
                return shape.Name;
        return null;
    }

    // ---- Klavye: tam ekranda Esc çıkar; + / - yakınlaştırır; oklar kaydırır ----
    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        float step = UiKit.Scale(80) / Math.Max(0.0001F, scale);
        switch (e.KeyCode)
        {
            case Keys.Escape when Fullscreen:
                FullscreenToggled?.Invoke();
                break;
            case Keys.Escape:
                tip = null;
                tipPinned = false;
                break;
            case Keys.Add:
            case Keys.Oemplus:
                ZoomBy(1.6F);
                break;
            case Keys.Subtract:
            case Keys.OemMinus:
                ZoomBy(1 / 1.6F);
                break;
            case Keys.Left: center.X -= step; userMoved = true; break;
            case Keys.Right: center.X += step; userMoved = true; break;
            case Keys.Up: center.Y -= step; userMoved = true; break;
            case Keys.Down: center.Y += step; userMoved = true; break;
            default:
                base.OnKeyDown(e);
                return;
        }
        e.Handled = true;
        Invalidate();
    }

    // ---- İl seçimi menüsü ----
    private void ShowProvinceMenu(Rectangle anchor)
    {
        provinceMenu.Items.Clear();
        Font font = AppFonts.Body(9F);
        ToolStripMenuItem Item(string text, bool check, Action act)
        {
            ToolStripMenuItem item = new(text) { Checked = check, ForeColor = UiTheme.TextPrimaryDark, Font = font };
            item.Click += (sender, e) => act();
            return item;
        }
        provinceMenu.Items.Add(Item(AllProvinces, SelectedProvince == null, () =>
        {
            SelectProvince(null, zoom: false);
            ResetView();
        }));
        if (activeProvinces.Count > 0)
        {
            provinceMenu.Items.Add(new ToolStripSeparator());
            provinceMenu.Items.Add(new ToolStripLabel("Görev bulunan iller") { ForeColor = UiTheme.TextSecondaryDark, Font = AppFonts.Body(8F, FontStyle.Bold) });
            foreach (var (province, count) in activeProvinces)
                provinceMenu.Items.Add(Item($"{province.Name}  ·  {count} görev", SelectedProvince?.Name == province.Name,
                    () => SelectProvince(province)));
        }
        provinceMenu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem others = new("Diğer iller") { ForeColor = UiTheme.TextPrimaryDark, Font = font };
        HashSet<string> listed = activeProvinces.Select(p => p.Province.Name).ToHashSet();
        foreach (Province province in ProvinceCatalog.All.Where(p => !listed.Contains(p.Name))
                     .OrderBy(p => p.Name, StringComparer.Create(Dash.Turkish, true)))
            others.DropDownItems.Add(Item(province.Name, SelectedProvince?.Name == province.Name, () => SelectProvince(province)));
        if (others.DropDown is ToolStripDropDownMenu menu)
        {
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            menu.MaximumSize = new Size(0, UiKit.Scale(420));
        }
        provinceMenu.Items.Add(others);
        provinceMenu.Renderer = new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false };
        provinceMenu.Show(this, new Point(anchor.X, anchor.Bottom + UiKit.Scale(4)));
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        private static Color Back => UiTheme.SurfaceDarkElevated;
        private static Color Hot => Dash.Mix(UiTheme.SurfaceDarkElevated, UiTheme.Cyan, 0.2);
        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuBorder => UiTheme.BorderDark;
        public override Color MenuItemBorder => Dash.Alpha(UiTheme.Cyan, 140);
        public override Color MenuItemSelected => Hot;
        public override Color MenuItemSelectedGradientBegin => Hot;
        public override Color MenuItemSelectedGradientEnd => Hot;
        public override Color MenuItemPressedGradientBegin => Hot;
        public override Color MenuItemPressedGradientEnd => Hot;
        public override Color SeparatorDark => UiTheme.BorderDark;
        public override Color SeparatorLight => UiTheme.BorderDark;
        public override Color CheckBackground => Dash.Mix(Back, UiTheme.Cyan, 0.3);
        public override Color CheckSelectedBackground => Dash.Mix(Back, UiTheme.Cyan, 0.4);
        public override Color CheckPressedBackground => Dash.Mix(Back, UiTheme.Cyan, 0.4);
    }

    public override void ApplyTheme(bool dark)
    {
        baseKey = "";
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            baseImage?.Dispose();
            foreach (var item in screenShapes)
                item.Screen.Dispose();
            screenShapes.Clear();
            provinceMenu.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---- Açık ve kapalı el imleçleri (Windows'ta hazır "tutma" imleci yoktur) ----
    private static class Hands
    {
        public static Cursor Open => open.Value;
        public static Cursor Closed => closed.Value;
        private static readonly Lazy<Cursor> open = new(() => Make(false));
        private static readonly Lazy<Cursor> closed = new(() => Make(true));

        [StructLayout(LayoutKind.Sequential)]
        private struct IconInfo
        {
            public bool Icon;
            public int HotspotX;
            public int HotspotY;
            public IntPtr Mask;
            public IntPtr Color;
        }

        [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr icon, ref IconInfo info);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconIndirect(ref IconInfo info);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);

        private static Cursor Make(bool grab)
        {
            try
            {
                int size = UiKit.Scale(32);
                using Bitmap bitmap = new(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(size / 32F, size / 32F);
                    using GraphicsPath hand = new(FillMode.Winding);
                    if (grab)
                    {
                        foreach (RectangleF finger in new RectangleF[] { new(9, 10, 3.8F, 7), new(12.8F, 9, 3.8F, 8), new(16.6F, 9, 3.8F, 8), new(20.4F, 10, 3.6F, 7) })
                            hand.AddPath(Dash.Round(finger, 1.9F), false);
                        hand.AddPath(Dash.Round(new RectangleF(8.5F, 13, 15.5F, 12), 4.5F), false);
                        hand.AddPath(Dash.Round(new RectangleF(6, 14.5F, 5, 4.5F), 2.2F), false);
                    }
                    else
                    {
                        foreach (RectangleF finger in new RectangleF[] { new(9, 6, 3.8F, 12), new(12.8F, 3.5F, 3.8F, 14), new(16.6F, 4.5F, 3.8F, 13), new(20.4F, 7, 3.6F, 11) })
                            hand.AddPath(Dash.Round(finger, 1.9F), false);
                        hand.AddPath(Dash.Round(new RectangleF(8.5F, 13, 15.5F, 13), 4.5F), false);
                        using GraphicsPath thumb = Dash.Round(new RectangleF(4.5F, 12.5F, 3.8F, 9.5F), 1.9F);
                        using Matrix turn = new();
                        turn.RotateAt(-38, new PointF(8.5F, 21));
                        thumb.Transform(turn);
                        hand.AddPath(thumb, false);
                    }
                    using Pen outline = new(Color.Black, 2.4F) { LineJoin = LineJoin.Round };
                    g.DrawPath(outline, hand);
                    using SolidBrush white = new(Color.White);
                    g.FillPath(white, hand);
                }
                IntPtr icon = bitmap.GetHicon();
                IconInfo info = new();
                GetIconInfo(icon, ref info);
                info.Icon = false;
                info.HotspotX = size / 2;
                info.HotspotY = size / 2;
                IntPtr cursor = CreateIconIndirect(ref info);
                DeleteObject(info.Mask);
                DeleteObject(info.Color);
                DestroyIcon(icon);
                return cursor == IntPtr.Zero ? (grab ? Cursors.SizeAll : Cursors.Hand) : new Cursor(cursor);
            }
            catch (Exception)
            {
                return grab ? Cursors.SizeAll : Cursors.Hand;
            }
        }
    }
}
