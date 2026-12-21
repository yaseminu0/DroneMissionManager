using System.Drawing.Text;
using System.Runtime.InteropServices;
using DroneMissionManager.Common;

namespace DroneMissionManager.Forms;

// Başlıklarda Outfit, gövde metninde Roboto kullanılır. Yazı tipleri bilgisayara
// kurulmaz; yalnızca bu uygulama için belleğe yüklenir.
internal static class AppFonts
{
    private const string Fallback = "Segoe UI";
    // Her dosya kendi koleksiyonundadır: GDI+ aynı koleksiyona eklenen birden çok
    // bellek yazı tipini bazı açılışlarda eksik yükler.
    private static readonly List<PrivateFontCollection> Collections = new();
    private static readonly Dictionary<(string, float, FontStyle), Font> Cache = new();

    [DllImport("gdi32.dll")]
    private static extern IntPtr AddFontMemResourceEx(IntPtr font, int size, IntPtr reserved, out int count);

    static AppFonts()
    {
        foreach (string file in new[]
        {
            // Kalın dosya önce gelir; kalın yazı normalinden türetilmez.
            "Outfit-Bold.ttf", "Outfit-Regular.ttf", "Outfit-SemiBold.ttf",
            "Roboto-Bold.ttf", "Roboto-Regular.ttf"
        })
        {
            byte[] bytes = AppResources.Read(file);
            // Bellek uygulama kapanana kadar yazı tipi tarafından kullanılır.
            IntPtr memory = Marshal.AllocCoTaskMem(bytes.Length);
            Marshal.Copy(bytes, 0, memory, bytes.Length);
            PrivateFontCollection collection = new();
            collection.AddMemoryFont(memory, bytes.Length);
            Collections.Add(collection);
            AddFontMemResourceEx(memory, bytes.Length, IntPtr.Zero, out _);
        }
    }

    public static Font Heading(float size, FontStyle style = FontStyle.Bold) => Get("Outfit", size, style);

    public static Font Body(float size, FontStyle style = FontStyle.Regular) => Get("Roboto", size, style);

    // Grafik, harita ve HTML kartları yazı tipini adıyla arar ve belleğe yüklenen
    // yazı tiplerini göremez; bu yüzden Windows'ta kurulu yazı tipi kullanılır.
    public static Font Installed(float size, FontStyle style = FontStyle.Regular) => Get(Fallback, size, style);

    // Aynı yazı tipi her kullanımda yeniden oluşturulmaz.
    private static Font Get(string family, float size, FontStyle style)
    {
        if (!Cache.TryGetValue((family, size, style), out Font? font))
        {
            FontFamily? found = Collections.SelectMany(collection => collection.Families)
                .FirstOrDefault(f => f.Name == family && f.IsStyleAvailable(style));
            font = found == null ? new Font(Fallback, size, style) : new Font(found, size, style);
            Cache[(family, size, style)] = font;
        }
        return font;
    }
}
