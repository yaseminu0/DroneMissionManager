using System.Drawing.Drawing2D;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DroneMissionManager.Common;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// Giriş ekranının sol yarısı: eğik bir düzlem üzerinde Elazığ'ın gerçek il sınırı,
// gölleri ve ilçe merkezleri (OpenStreetMap), ortada İHA görseli. Hiçbir canlı veri
// gösterilmez; çizim, boyut değişince bir kez hazırlanıp önbellekten basılır.
internal sealed class LoginScene : Control
{
    private static readonly Color Deep = ColorTranslator.FromHtml("#050C18");
    private static readonly Color Navy = ColorTranslator.FromHtml("#0B1B33");
    private static readonly Color Glow = ColorTranslator.FromHtml("#2EC4E6");
    private static readonly Color Silver = ColorTranslator.FromHtml("#C9D6E5");
    private static readonly Color Muted = ColorTranslator.FromHtml("#8FA6C2");
    private const double Radius = 0.74;          // düzlemin yarı genişliği (derece)

    private readonly Image drone;
    private Bitmap? cache;

    public LoginScene()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        using MemoryStream stream = new(AppResources.Read("login-drone.png"));
        drone = new Bitmap(Image.FromStream(stream));
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        cache?.Dispose();
        cache = null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 10 || Height < 10)
            return;
        cache ??= Render(Width, Height);
        e.Graphics.DrawImageUnscaled(cache, 0, 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            cache?.Dispose();
            drone.Dispose();
        }
        base.Dispose(disposing);
    }

    private Bitmap Render(int width, int height)
    {
        Bitmap bitmap = new(width, height);
        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        using (LinearGradientBrush back = new(new Rectangle(0, 0, width, height), Navy, Deep, 90F))
            g.FillRectangle(back, 0, 0, width, height);

        RegionMap region = ProvinceCatalog.Region;
        Plane plane = new(width, height, region.Center.Latitude, region.Center.Longitude);
        DrawGrid(g, plane);
        DrawRegion(g, plane, region);
        DrawCenter(g, plane, region);
        DrawDrone(g, plane);
        DrawBrand(g, width);
        DrawFooter(g, width, height);
        return bitmap;
    }

    // Uzaklaştıkça daralan ve solan koordinat ızgarası.
    private static void DrawGrid(Graphics g, Plane plane)
    {
        // Her parça, ufka yaklaştıkça daha saydam çizilir.
        void Segment(double u1, double v1, double u2, double v2)
        {
            double near = Math.Clamp(((v1 + v2) / 2 + 1.3) / 2.6, 0, 1);
            using Pen pen = new(Color.FromArgb((int)(4 + 30 * near), Glow), 1);
            g.DrawLine(pen, plane.Map(u1, v1), plane.Map(u2, v2));
        }
        for (double step = -2.2; step <= 2.21; step += 0.1)
            for (int i = 0; i < 20; i++)
            {
                double a = -1.3 + i * 0.13, b = a + 0.13;
                Segment(step, a, step, b);
                if (Math.Abs(step) <= 1.31)
                    Segment(-2.2 + (i * 4.4 / 20), step, -2.2 + ((i + 1) * 4.4 / 20), step);
            }
    }

    private static void DrawRegion(Graphics g, Plane plane, RegionMap region)
    {
        string center = region.Center.Name;
        foreach (RegionShape province in region.Provinces)
            foreach (var ring in province.Rings)
            {
                PointF[] points = ring.Select(p => plane.Map(p.Lat, p.Lon, true)).ToArray();
                if (points.Length < 3)
                    continue;
                bool home = province.Name == center;
                using SolidBrush fill = new(Color.FromArgb(home ? 34 : 10, Glow));
                using Pen edge = new(Color.FromArgb(home ? 190 : 55, Glow), home ? 1.6F : 1F);
                g.FillPolygon(fill, points);
                g.DrawPolygon(edge, points);
            }

        using SolidBrush water = new(ColorTranslator.FromHtml("#123A63"));
        using Pen shore = new(Color.FromArgb(150, ColorTranslator.FromHtml("#3D7FB8")));
        foreach (RegionShape lake in region.Lakes)
            foreach (var ring in lake.Rings)
            {
                PointF[] points = ring.Select(p => plane.Map(p.Lat, p.Lon, true)).ToArray();
                if (points.Length < 3)
                    continue;
                g.FillPolygon(water, points);
                g.DrawPolygon(shore, points);
            }

        // Etiketler çakışırsa yazılmaz; il merkezinin yazısı için yer ayrılır.
        Font small = AppFonts.Body(7.5F);
        using SolidBrush dot = new(Color.FromArgb(170, Silver));
        using SolidBrush label = new(Color.FromArgb(130, Muted));
        PointF c = plane.Map(region.Center.Latitude, region.Center.Longitude, true);
        List<RectangleF> used = new() { new RectangleF(c.X - 110, c.Y - 4, 220, 50) };
        foreach (MapPlace district in region.Districts)
        {
            PointF p = plane.Map(district.Latitude, district.Longitude, true);
            g.FillEllipse(dot, p.X - 2.5F, p.Y - 2.5F, 5, 5);
            string text = district.Name.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            SizeF size = g.MeasureString(text, small);
            RectangleF box = new(p.X + 6, p.Y - 7, size.Width, size.Height);
            if (used.Any(r => r.IntersectsWith(box)) || box.Right > plane.Width - 4)
                continue;
            used.Add(box);
            g.DrawString(text, small, label, box.Location);
        }
    }

    // İl merkezi: halkalar, ilçe merkezlerine giden ince bağlar ve gerçek koordinat.
    private static void DrawCenter(Graphics g, Plane plane, RegionMap region)
    {
        PointF c = plane.Map(region.Center.Latitude, region.Center.Longitude, true);
        foreach (string name in new[] { "Keban", "Sivrice", "Baskil", "Kovancılar" })
        {
            MapPlace? district = region.Districts.FirstOrDefault(d => d.Name == name);
            if (district == null)
                continue;
            PointF p = plane.Map(district.Latitude, district.Longitude, true);
            using LinearGradientBrush fade = new(c, p, Color.FromArgb(170, Glow), Color.FromArgb(30, Glow));
            using Pen link = new(fade, 1.3F);
            g.DrawLine(link, c, p);
            using SolidBrush halo = new(Color.FromArgb(60, Glow));
            g.FillEllipse(halo, p.X - 7, p.Y - 4, 14, 8);
        }

        float unit = plane.Width * 0.075F;
        int[] alpha = { 150, 95, 55 };
        for (int i = 0; i < 3; i++)
        {
            float rx = unit * (i + 1) * 1.35F, ry = rx * 0.42F;
            using Pen ring = new(Color.FromArgb(alpha[i], Glow), i == 0 ? 1.6F : 1F) { DashStyle = i == 2 ? DashStyle.Dash : DashStyle.Solid };
            g.DrawEllipse(ring, c.X - rx, c.Y - ry, rx * 2, ry * 2);
        }
        using (GraphicsPath glowPath = new())
        {
            glowPath.AddEllipse(c.X - unit * 1.6F, c.Y - unit * 0.7F, unit * 3.2F, unit * 1.4F);
            using PathGradientBrush spot = new(glowPath) { CenterColor = Color.FromArgb(90, Glow), SurroundColors = new[] { Color.FromArgb(0, Glow) } };
            g.FillPath(spot, glowPath);
        }
        using SolidBrush core = new(Glow);
        g.FillEllipse(core, c.X - 4, c.Y - 4, 8, 8);

        using StringFormat centered = new() { Alignment = StringAlignment.Center };
        using SolidBrush white = new(Color.White);
        using SolidBrush muted = new(Muted);
        g.DrawString("ELAZIĞ", AppFonts.Heading(13F), white, c.X, c.Y + 10, centered);
        g.DrawString($"{region.Center.Latitude:0.0000}° K · {region.Center.Longitude:0.0000}° D",
            AppFonts.Body(7.5F), muted, c.X, c.Y + 32, centered);
    }

    private void DrawDrone(Graphics g, Plane plane)
    {
        float width = Math.Min(plane.Width * 0.78F, drone.Width * 1.25F);
        float height = width * drone.Height / drone.Width;
        float top = Math.Max(plane.Height * 0.20F, plane.Horizon - height * 0.78F);
        g.DrawImage(drone, (plane.Width - width) / 2, top, width, height);
    }

    private static void DrawBrand(Graphics g, int width)
    {
        int margin = UiKit.Scale(34), logo = UiKit.Scale(52);
        SvgImage svg = AppIcons.Get(AppIcons.Drone);
        using (Image image = SvgBitmap.Create(svg).Render(new Size(logo, logo), null, DefaultBoolean.True, DefaultBoolean.False))
            g.DrawImage(image, margin, margin, logo, logo);

        using SolidBrush white = new(Color.White);
        using SolidBrush silver = new(Muted);
        float left = margin + logo + UiKit.Scale(14);
        Font title = AppFonts.Heading(width < UiKit.Scale(520) ? 17F : 21F);
        g.DrawString("DroneMissionManager", title, white, left, margin - UiKit.Scale(4));
        g.DrawString("Commercial UAV Fleet & Mission Management", AppFonts.Body(10F), silver,
            left + 2, margin + UiKit.Scale(30));
    }

    private static void DrawFooter(Graphics g, int width, int height)
    {
        int margin = UiKit.Scale(28);
        Rectangle box = new(margin, height - margin - UiKit.Scale(58), Math.Min(width - margin * 2, UiKit.Scale(400)), UiKit.Scale(58));
        using (GraphicsPath path = Drawing.RoundedRectangle(box, UiKit.Scale(8)))
        {
            using SolidBrush glass = new(Color.FromArgb(170, ColorTranslator.FromHtml("#0A1A30")));
            using Pen edge = new(Color.FromArgb(110, ColorTranslator.FromHtml("#3A5C86")));
            g.FillPath(glass, path);
            g.DrawPath(edge, path);
        }
        using SolidBrush white = new(Silver);
        using SolidBrush muted = new(Muted);
        g.DrawString("İHA FİLO VE GÖREV YÖNETİM SİSTEMİ", AppFonts.Heading(9.5F), white,
            box.X + UiKit.Scale(14), box.Y + UiKit.Scale(10));
        g.DrawString("Filo · görev planlama · uçuş kayıtları · bakım", AppFonts.Body(8.5F), muted,
            box.X + UiKit.Scale(14), box.Y + UiKit.Scale(32));

        using StringFormat right = new() { Alignment = StringAlignment.Far };
        g.DrawString("Harita: © OpenStreetMap katkıcıları", AppFonts.Body(7F), muted,
            width - UiKit.Scale(12), height - UiKit.Scale(20), right);
    }

    // Enlem/boylamı eğik düzleme yansıtır: kuzey uzakta (üstte ve dar), güney yakında.
    private readonly struct Plane
    {
        private readonly double latitude, longitude, scale;
        public float Width { get; }
        public float Height { get; }
        public float Horizon { get; }

        public Plane(int width, int height, double latitude, double longitude)
        {
            Width = width;
            Height = height;
            Horizon = height * 0.50F;
            this.latitude = latitude;
            this.longitude = longitude;
            scale = Math.Cos(latitude * Math.PI / 180);
        }

        public PointF Map(double lat, double lon, bool geographic)
        {
            double u = (lon - longitude) * scale / Radius;
            double v = -(lat - latitude) / Radius;
            return Map(u, v);
        }

        // u: -1 (batı) .. 1 (doğu), v: -1 (kuzey) .. 1 (güney)
        public PointF Map(double u, double v)
        {
            double t = Math.Clamp((v + 1.3) / 2.6, 0, 1);        // 0 = ufuk, 1 = ön kenar
            double depth = 0.45 + 0.75 * t;                       // ön taraf daha geniş
            double y = Horizon + (Height - Horizon) * (t * (0.55 + 0.45 * t)) * 1.05;
            return new PointF((float)(Width / 2 + u * Width * 0.58 * depth), (float)y);
        }
    }
}
