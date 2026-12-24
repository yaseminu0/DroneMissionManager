using System.Text.Json;
using DroneMissionManager.Common;

namespace DroneMissionManager.Services;

// Yapay zekâ ayarları (Ollama adresi ve model adı). Gizli bilgi değildir; bu bilgisayarda
// %LOCALAPPDATA%\DroneMissionManager\assistant.json dosyasında saklanır.
// Gizlilik: filo verisi modele gönderildiği için yalnızca bu bilgisayardaki (loopback) Ollama
// adreslerine izin verilir; uzak sunucuya veri gönderilmez.
public static class AssistantSettings
{
    public const string DefaultUrl = "http://localhost:11434/";
    public const string DefaultModel = "qwen2.5:3b";

    private sealed record Content(string Url = DefaultUrl, string Model = DefaultModel);

    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroneMissionManager", "assistant.json");

    private static Content? cached;

    public static Uri Url => new(Read().Url);
    public static string Model => Read().Model;

    public static event Action? Changed;

    public static void Save(string url, string model)
    {
        Uri address = Validate(url);
        string name = model.Trim();
        if (name.Length is 0 or > 80 || name.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new InputValidationException("Model adı boş olamaz ve boşluk içeremez (örn. qwen2.5:3b).");
        Content content = new(address.ToString(), name);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(content));
        cached = content;
        Changed?.Invoke();
    }

    public static Uri Validate(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? address) || address.Scheme is not ("http" or "https"))
            throw new InputValidationException("Geçerli bir adres yazın (örn. http://localhost:11434/).");
        if (!address.IsLoopback)
            throw new InputValidationException("Gizlilik nedeniyle yalnızca bu bilgisayardaki Ollama adresine (localhost / 127.0.0.1) izin verilir.");
        return new Uri(address.GetLeftPart(UriPartial.Authority) + "/");
    }

    private static Content Read()
    {
        if (cached != null)
            return cached;
        try
        {
            Content content = JsonSerializer.Deserialize<Content>(File.ReadAllText(FilePath)) ?? new Content();
            Validate(content.Url);
            return cached = content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or DomainException)
        {
            return cached = new Content();
        }
    }
}
