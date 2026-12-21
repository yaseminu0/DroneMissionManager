using System.Reflection;

namespace DroneMissionManager.Common;

// Uygulamanın içine gömülü dosyalar (yazı tipi, simge, harita).
internal static class AppResources
{
    public static byte[] Read(string name)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new FileNotFoundException(name);
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
