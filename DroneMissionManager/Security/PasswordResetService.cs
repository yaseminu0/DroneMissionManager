using System.Collections.Concurrent;
using System.Security.Cryptography;
using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Security;

// E-postayla parola sıfırlama. Altı haneli kod yalnızca bellekte, özeti alınarak tutulur
// (veritabanı şeması değişmez); 15 dakika geçerlidir ve 5 yanlış denemede iptal olur.
public sealed class PasswordResetService
{
    private sealed record PendingCode(int UserId, string Hash, DateTime ExpiresAt)
    {
        public int Attempts { get; set; }
    }

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private const int MaximumAttempts = 5;
    private static readonly ConcurrentDictionary<string, PendingCode> Pending = new();

    public static bool IsAvailable => EmailService.IsConfigured;

    // Hesap yoksa da aynı yanıt döner; böylece ekran hangi adreslerin kayıtlı olduğunu ele vermez.
    public ResetResult RequestCode(string login)
    {
        try
        {
            SmtpSettings? settings = SmtpSettings.FromEnvironment();
            if (settings == null)
                return ResetResult.Fail("E-posta sunucusu (SMTP) yapılandırılmamış.");
            string name = User.Normalize(login);
            if (name.Length == 0)
                return ResetResult.Fail("Kullanıcı adınızı veya e-postanızı yazın.");

            using AppDbContext db = new();
            User? user = db.Users.SingleOrDefault(u => (u.Username == name || u.Email == name) && u.IsActive);
            if (user != null)
            {
                string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
                Pending[name] = new PendingCode(user.Id, PasswordHasher.Hash(code), DateTime.UtcNow + Lifetime);
                new EmailService(settings).Send(user.Email, "DroneMissionManager parola sıfırlama kodu",
                    $"Merhaba {user.FullName},\n\nParola sıfırlama kodunuz: {code}\n\n" +
                    "Kod 15 dakika geçerlidir. Bu isteği siz yapmadıysanız e-postayı dikkate almayın.\n\nDroneMissionManager");
            }
            return ResetResult.Ok("Hesap kayıtlıysa, hesaba tanımlı e-posta adresine 6 haneli bir kod gönderildi.");
        }
        catch (Exception exception)
        {
            return ResetResult.Fail("E-posta gönderilemedi: " + ErrorMessages.From(exception));
        }
    }

    public ResetResult Reset(string login, string code, string newPassword)
    {
        try
        {
            string name = User.Normalize(login);
            if (!Pending.TryGetValue(name, out PendingCode? pending) || DateTime.UtcNow > pending.ExpiresAt)
            {
                Pending.TryRemove(name, out _);
                return ResetResult.Fail("Kod geçersiz veya süresi dolmuş. Yeni kod isteyin.");
            }
            if (!PasswordHasher.Verify(code.Trim(), pending.Hash))
            {
                if (++pending.Attempts >= MaximumAttempts)
                    Pending.TryRemove(name, out _);
                return ResetResult.Fail("Kod hatalı.");
            }
            PasswordHasher.EnsureStrong(newPassword);

            using AppDbContext db = new();
            User user = db.Users.Find(pending.UserId) ?? throw new BusinessRuleException("Hesap bulunamadı.");
            user.PasswordHash = PasswordHasher.Hash(newPassword);
            db.SaveChanges();
            Pending.TryRemove(name, out _);
            AuthenticationService.ClearFailures();
            return ResetResult.Ok("Parolanız değiştirildi. Yeni parolanızla giriş yapabilirsiniz.");
        }
        catch (Exception exception)
        {
            return ResetResult.Fail(ErrorMessages.From(exception));
        }
    }
}

public sealed record ResetResult(bool Succeeded, string Message)
{
    public static ResetResult Ok(string message) => new(true, message);
    public static ResetResult Fail(string message) => new(false, message);
}
