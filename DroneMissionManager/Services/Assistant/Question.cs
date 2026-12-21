using System.Globalization;
using System.Text.RegularExpressions;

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
    // Olumsuz sorular da özel bir yanıtlayıcısı yoksa yapay zekâya bırakılır.
    public bool IsNegated => Words.Any(w =>
        NegativeVerb.IsMatch(w) ||
        w.StartsWith("degil") || w.StartsWith("haric") || w.StartsWith("disinda"));

    // "tamamlanmadı", "tamamlanmamış", "tamamlanmayan", "bitmedi", "bitmez"...
    // ("tamamlanma" isimdir, olumsuz sayılmaz.)
    private static readonly Regex NegativeVerb = new("^.{2,}m[ae](di|mis|yan|yen|z$|zlar|zler)");

    public bool UsesOnly(params string[] stems) => !IsNegated && HasOnly(stems);

    public bool HasOnly(params string[] stems) =>
        Words.All(w => Fillers.Contains(w) || stems.Any(s => w.StartsWith(s)));
}
