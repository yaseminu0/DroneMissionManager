using System.Globalization;

namespace DroneMissionManager.Services.Assistant;

// Soruyu sadeleştirilmiş kelimelere ayırır.
public sealed class Question
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    // Anlamı değiştirmeyen kelimeler.
    private static readonly HashSet<string> Fillers = new()
    {
        "bir", "bu", "su", "an", "anda", "tane", "adet", "kac", "sayi", "sayisi", "sayilari", "ne", "nedir",
        "neler", "nelerdir", "hangi", "hangisi", "hangileri", "var", "mi", "mu", "kayitli", "kayit", "kaydi",
        "kayitlari", "kayitlarini", "kayitlarinda", "sistemde", "sistemdeki", "toplam", "goster", "gosterir", "misin",
        "listele", "soyle", "olan", "olarak", "lutfen", "bana", "durumda", "simdiye", "kadar"
    };

    public IReadOnlyList<string> Words { get; }

    public Question(string text)
    {
        string lower = text.ToLower(Turkish)
            .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u')
            .Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c').Replace('â', 'a');

        Words = new string(lower.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    public bool Has(params string[] stems) => Words.Any(w => stems.Any(s => w.StartsWith(s)));

    public bool AsksCount => Has("kac", "sayi");

    // Tanınmayan bir kelime (ör. bir şehir adı) varsa hazır cevap verilmez;
    // aksi halde filtre yok sayılıp yanlış bir sayı söylenebilirdi.
    // Olumsuz sorular da (ör. "tamamlanmayan") yapay zekâya bırakılır.
    private bool IsNegated => Words.Any(w =>
        w.Contains("mayan") || w.Contains("meyen") || w.Contains("mamis") || w.Contains("memis") ||
        w.StartsWith("degil") || w.StartsWith("haric") || w.StartsWith("disinda"));

    public bool UsesOnly(params string[] stems) =>
        !IsNegated && Words.All(w => Fillers.Contains(w) || stems.Any(s => w.StartsWith(s)));
}
