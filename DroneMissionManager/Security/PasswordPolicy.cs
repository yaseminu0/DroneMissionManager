using DroneMissionManager.Common;

namespace DroneMissionManager.Security;

// E-postayla parola sıfırlamada kullanılan parola kuralları. Arayüz anlık geri bildirim için,
// PasswordResetService ise arayüz atlansa bile kuralı uygulamak için aynı sınıfı kullanır.
public static class PasswordPolicy
{
    public const int MinimumLength = 10;
    public const int StrongLength = 14;

    // Kısa açıklama (giriş alanı ipucu ve diyaloglar için).
    public const string ShortHint = "En az 10 karakter; büyük, küçük harf, rakam ve özel karakter (Türkçe harf ve boşluk yok)";

    public enum Requirement { Length, Upper, Lower, Digit, Symbol, Characters }

    public sealed record RuleResult(Requirement Rule, string Text, bool Met);

    // İzin verilen karakterler: boşluk hariç yazdırılabilir ASCII (! ile ~ arası).
    // Türkçe/Arapça harfler, boşluk ve görünmeyen karakterler kabul edilmez.
    public static bool IsAllowed(char c) => c is >= '!' and <= '~';

    public static bool IsSymbol(char c) => IsAllowed(c) && !char.IsAsciiLetterOrDigit(c);

    public static IReadOnlyList<RuleResult> Evaluate(string? password)
    {
        string text = password ?? "";
        return new[]
        {
            new RuleResult(Requirement.Length, $"En az {MinimumLength} karakter", text.Length >= MinimumLength),
            new RuleResult(Requirement.Upper, "En az bir büyük harf (A-Z)", text.Any(char.IsAsciiLetterUpper)),
            new RuleResult(Requirement.Lower, "En az bir küçük harf (a-z)", text.Any(char.IsAsciiLetterLower)),
            new RuleResult(Requirement.Digit, "En az bir rakam (0-9)", text.Any(char.IsAsciiDigit)),
            new RuleResult(Requirement.Symbol, "En az bir özel karakter (! @ # $ % …)", text.Any(IsSymbol)),
            new RuleResult(Requirement.Characters, "Yalnızca İngilizce harf, rakam ve sembol (boşluk yok)",
                text.Length > 0 && text.All(IsAllowed))
        };
    }

    // 0: boş, 1: zayıf, 2: orta, 3: iyi, 4: güçlü. Geçersiz karakter varsa 1'i geçmez.
    public static int Strength(string? password)
    {
        string text = password ?? "";
        if (text.Length == 0)
            return 0;
        IReadOnlyList<RuleResult> rules = Evaluate(text);
        if (!rules.First(r => r.Rule == Requirement.Characters).Met)
            return 1;
        int met = rules.Count(r => r.Rule != Requirement.Characters && r.Met);
        return met switch
        {
            <= 2 => 1,
            <= 4 => 2,
            _ => text.Length >= StrongLength ? 4 : 3
        };
    }

    public static string StrengthText(int strength) => strength switch
    {
        0 => "",
        1 => "Zayıf",
        2 => "Orta",
        3 => "İyi",
        _ => "Güçlü"
    };

    // Karşılanmayan ilk kural veya eşleşme hatası; sorun yoksa null. Geçersiz karakter önce
    // bildirilir: "Şifre..." gibi bir parolada asıl sorun büyük harf değil, Ş harfidir.
    public static string? FirstProblem(string? password, string? confirmation)
    {
        IReadOnlyList<RuleResult> rules = Evaluate(password);
        RuleResult? failed = rules.FirstOrDefault(r => r.Rule == Requirement.Characters && !r.Met && (password ?? "").Length > 0)
                             ?? rules.FirstOrDefault(r => !r.Met);
        if (failed != null)
            return failed.Rule == Requirement.Characters
                ? "Parola yalnızca İngilizce harf, rakam ve sembol içerebilir; boşluk, Türkçe veya Arapça harf kullanılamaz."
                : $"Parola kuralı karşılanmadı: {char.ToLower(failed.Text[0], System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))}{failed.Text[1..]}.";
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
            return "Yeni parola ile tekrarı birbirini tutmuyor.";
        return null;
    }

    public static void Ensure(string? password, string? confirmation)
    {
        if (FirstProblem(password, confirmation) is string problem)
            throw new InputValidationException(problem);
    }
}
