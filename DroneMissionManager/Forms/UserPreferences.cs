using System.Text.Json;

namespace DroneMissionManager.Forms;

// Yalnızca görünüm tercihi saklanır; bağlantı bilgisi veya parola yazılmaz.
internal static class UserPreferences
{
    private sealed record Content(bool DarkMode);

    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DroneMissionManager", "preferences.json");

    public static bool LoadDarkMode()
    {
        try
        {
            return JsonSerializer.Deserialize<Content>(File.ReadAllText(FilePath))?.DarkMode ?? true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return true;   // ilk açılışta dosya yoktur
        }
    }

    public static void SaveDarkMode(bool dark)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Content(dark)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Tercih kaydedilemezse tema bu oturumda yine de geçerlidir.
            System.Diagnostics.Debug.WriteLine(exception);
        }
    }
}
