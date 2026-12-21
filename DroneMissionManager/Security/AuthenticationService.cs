using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Security;

// Giriş, ilk yönetici hesabı ve parola değiştirme.
public sealed class AuthenticationService
{
    public const string DefaultUsername = "admin";
    public const string DefaultPassword = "[REDACTED]";   // yalnızca ilk giriş içindir

    private const int MaximumFailures = 5;
    private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(30);
    // Olmayan kullanıcıda da aynı hesap yapılır; süre, hesabın varlığını ele vermez.
    private static readonly Lazy<string> UnknownUserHash = new(() => PasswordHasher.Hash("unknown-user"));

    private static int failures;
    private static DateTime lockedUntil;

    // Tablolar eksikse oluşturur; hiç kullanıcı yoksa ilk yöneticiyi ekler.
    // İlk yönetici bu çağrıda oluşturulduysa true döner.
    public bool Prepare()
    {
        using AppDbContext db = new();
        if (db.Database.GetPendingMigrations().Any())
            db.Database.Migrate();

        if (db.Users.Any())
            return false;
        db.Users.Add(new User
        {
            Username = DefaultUsername,
            FullName = "Sistem Yöneticisi",
            Email = "admin@dronemission.local",
            Role = User.Admin,
            PasswordHash = PasswordHasher.Hash(DefaultPassword)
        });
        db.SaveChanges();
        return true;
    }

    // Beklenen hatalar (yanlış parola, kilit, kapalı hesap) istisna değil sonuç olarak döner:
    // arka plan görevinde fırlatılan istisna hata ayıklayıcıyı durdurmaz, uygulama da hiç kırılmaz.
    public SignInResult TrySignIn(string login, string password)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(login))
                return SignInResult.Fail("Kullanıcı adınızı veya e-postanızı yazın.");
            if (string.IsNullOrEmpty(password))
                return SignInResult.Fail("Parolanızı yazın.");
            if (DateTime.UtcNow < lockedUntil)
                return SignInResult.Fail(
                    $"Çok fazla hatalı deneme. {Math.Ceiling((lockedUntil - DateTime.UtcNow).TotalSeconds)} saniye sonra tekrar deneyin.");

            string name = User.Normalize(login);
            using AppDbContext db = new();
            User? user = db.Users.SingleOrDefault(u => u.Username == name || u.Email == name);

            if (!PasswordHasher.Verify(password, user?.PasswordHash ?? UnknownUserHash.Value) || user == null)
            {
                RegisterFailure();
                return SignInResult.Fail(WrongCredentials);
            }
            if (!user.IsActive)
                return SignInResult.Fail("Bu hesap devre dışı. Yöneticinize başvurun.");

            failures = 0;
            user.LastLoginAt = DateTime.UtcNow;
            db.SaveChanges();
            UserSession.Start(user, password == DefaultPassword);
            return SignInResult.Ok(user);
        }
        catch (Exception exception)
        {
            return SignInResult.Fail(ErrorMessages.From(exception));
        }
    }

    public const string WrongCredentials = "Kullanıcı adı/e-posta veya parola hatalı.";

    // Testler ve eski çağrılar için: başarısızlıkta BusinessRuleException fırlatır.
    public User SignIn(string login, string password)
    {
        SignInResult result = TrySignIn(login, password);
        return result.User ?? throw new BusinessRuleException(result.Error ?? WrongCredentials);
    }

    // Parola sıfırlama sonrası kilit kalkar.
    internal static void ClearFailures()
    {
        failures = 0;
        lockedUntil = DateTime.MinValue;
    }

    public void ChangePassword(string current, string next)
    {
        PasswordHasher.EnsureStrong(next);
        using AppDbContext db = new();
        User user = db.Users.Find(UserSession.Current?.Id ?? 0)
            ?? throw new BusinessRuleException("Oturum bulunamadı. Yeniden giriş yapın.");
        if (!PasswordHasher.Verify(current, user.PasswordHash))
            throw new BusinessRuleException("Mevcut parola hatalı.");
        if (next == current)
            throw new InputValidationException("Yeni parola eskisinden farklı olmalıdır.");

        user.PasswordHash = PasswordHasher.Hash(next);
        db.SaveChanges();
        UserSession.PasswordChanged();
    }

    private static void RegisterFailure()
    {
        if (++failures < MaximumFailures)
            return;
        failures = 0;
        lockedUntil = DateTime.UtcNow + LockDuration;
    }
}

public sealed record SignInResult(User? User, string? Error)
{
    public bool Succeeded => User != null;
    public static SignInResult Ok(User user) => new(user, null);
    public static SignInResult Fail(string error) => new(null, error);
}
