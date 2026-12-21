using System.Text.Json;

namespace DroneMissionManager.Forms;

// Yalnızca görünüm tercihi ve (istenirse) son kullanıcı adı saklanır;
// parola veya bağlantı bilgisi asla yazılmaz.
internal static class UserPreferences
{
    private sealed record Content(bool DarkMode = true, string? Username = null);

    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DroneMissionManager", "preferences.json");

    public static bool LoadDarkMode() => Read().DarkMode;

    public static void SaveDarkMode(bool dark) => Write(Read() with { DarkMode = dark });

    public static string? LoadUsername() => Read().Username;

    // null verilirse hatırlanan kullanıcı adı silinir.
    public static void SaveUsername(string? username) => Write(Read() with { Username = username });

    private static Content Read()
    {
        try
        {
            return JsonSerializer.Deserialize<Content>(File.ReadAllText(FilePath)) ?? new Content();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Content();   // ilk açılışta dosya yoktur
        }
    }

    private static void Write(Content content)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(content));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Tercih kaydedilemezse bu oturumda yine de geçerlidir.
            System.Diagnostics.Debug.WriteLine(exception);
        }
    }
}
