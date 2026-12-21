using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace DroneMissionManager.Forms;

// Kartlardaki dairesel yüzde göstergesi. HTML şablonları yay çizemediği için
// gösterge resim olarak üretilir; aynı değer ve renk için tek resim saklanır.
internal static class RingImage
{
    private static readonly Dictionary<(int, Color, Color, string, int), Image> Cache = new();

    public static Image Get(double? percent, Color color, string caption, int size)
    {
        int value = percent.HasValue ? (int)Math.Round(Math.Clamp(percent.Value, 0, 100)) : -1;
        var key = (value, color, UiTheme.SurfaceDarkElevated, caption, size);
        if (Cache.TryGetValue(key, out Image? image))
            return image;

        Bitmap bitmap = new(size, size);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float stroke = size * 0.085F;
        RectangleF ring = new(stroke, stroke, size - 2 * stroke - 1, size - 2 * stroke - 1);

        using (Pen track = new(UiTheme.SurfaceDarkHover, stroke))
            graphics.DrawEllipse(track, ring);
        if (value > 0)
        {
            using Pen arc = new(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawArc(arc, ring, -90, 360F * value / 100);
        }

        using StringFormat center = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using SolidBrush text = new(UiTheme.TextPrimaryDark);
        using SolidBrush muted = new(UiTheme.TextSecondaryDark);
        float middle = size / 2F;
        graphics.DrawString(value < 0 ? "—" : $"%{value}", AppFonts.Heading(size * 0.16F),
            text, new RectangleF(0, middle - size * 0.2F, size, size * 0.26F), center);
        graphics.DrawString(caption, AppFonts.Body(size * 0.075F), muted,
            new RectangleF(0, middle + size * 0.06F, size, size * 0.14F), center);
        Cache[key] = bitmap;
        return bitmap;
    }
}
