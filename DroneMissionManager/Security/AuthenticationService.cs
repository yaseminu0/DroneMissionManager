using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Services;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Security;

// Giriş, ilk yönetici hesabı ve parola değiştirme.
public sealed class AuthenticationService
{
    public const string DefaultUsername = "admin";

    // İlk yönetici parolası kodda tutulmaz. İlk kurulumda bu ortam değişkeni tanımlıysa onun değeri
    // kullanılır; tanımlı değilse güvenli rastgele bir parola üretilir ve yalnızca bir kez giriş
    // ekranında gösterilir. Her iki durumda da hesap MustChangePassword = true ile açılır; kullanıcı
    // yeni parola belirlemeden uygulamaya geçemez (LoginForm → ChangePasswordDialog zorunlu modu).
    public const string InitialPasswordVariable = "DRONE_ADMIN_INITIAL_PASSWORD";
    public const int InitialPasswordLength = 14;

    public const int MaximumFailures = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(5);

    // Olmayan kullanıcıda da aynı hesap yapılır; süre, hesabın varlığını ele vermez.
    private static readonly Lazy<string> UnknownUserHash = new(() => PasswordHasher.Hash("unknown-user"));

    // Kayıtlı olmayan adlar için bellekte sayaç: kilit iletisi kayıtlı hesaplarla aynıdır,
    // böylece "kilitlendi" yanıtı hesabın var olduğunu göstermez.
    private static readonly object Gate = new();
    private static readonly Dictionary<string, (int Failures, DateTime? LockedUntil)> UnknownNames = new();

    private readonly TimeProvider clock;

    public AuthenticationService() : this(TimeProvider.System) { }

    public AuthenticationService(TimeProvider clock) => this.clock = clock;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // Tablolar eksikse oluşturur; hiç kullanıcı yoksa ilk yöneticiyi ekler.
    // İlk yönetici bu çağrıda oluşturulduysa true döner.
    public bool Prepare() => Prepare(out _);

    // generatedPassword: parola rastgele üretildiyse, kullanıcıya bir kez gösterilmek üzere döner.
    // Ortam değişkeninden alındıysa veya yönetici zaten varsa null'dır. Parola hiçbir günlüğe,
    // denetim kaydına veya hata iletisine yazılmaz; veritabanına yalnızca PBKDF2 özeti kaydedilir.
    public bool Prepare(out string? generatedPassword)
    {
        generatedPassword = null;
        using AppDbContext db = new();
        if (db.Database.GetPendingMigrations().Any())
            db.Database.Migrate();
        if (db.Users.Any())
            return false;

        string? configured = Environment.GetEnvironmentVariable(InitialPasswordVariable);
        bool fromEnvironment = !string.IsNullOrEmpty(configured);
        if (fromEnvironment && PasswordPolicy.FirstProblem(configured, configured) != null)
            throw new InputValidationException(
                $"{InitialPasswordVariable} ortam değişkenindeki parola, parola kurallarını karşılamıyor ({PasswordPolicy.ShortHint}).");
        string password = fromEnvironment ? configured! : GenerateInitialPassword();

        db.Users.Add(new User
        {
            Username = DefaultUsername,
            FullName = "Sistem Yöneticisi",
            Email = "admin@dronemission.local",
            Role = User.Admin,
            PasswordHash = PasswordHasher.Hash(password),
            MustChangePassword = true
        });
        db.SaveChanges();
        if (!fromEnvironment)
            generatedPassword = password;
        return true;
    }

    // Parola kurallarını (PasswordPolicy) karşılayan, kriptografik olarak güvenli rastgele parola.
    // Karıştırılabilen karakterler (0/O, 1/l/I) kullanılmaz; ekrandan okunup yazılması kolaydır.
    public static string GenerateInitialPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%*?-+=";
        char[] chars = new char[InitialPasswordLength];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];
        RandomNumberGenerator.GetItems<char>(upper + lower + digits + symbols, chars.AsSpan(4));
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }

    // Beklenen hatalar (yanlış parola, kilit, kapalı hesap) istisna değil sonuç olarak döner.
    public SignInResult TrySignIn(string login, string password)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(login))
                return SignInResult.Fail("Kullanıcı adınızı veya e-postanızı yazın.");
            if (string.IsNullOrEmpty(password))
                return SignInResult.Fail("Parolanızı yazın.");

            string name = User.Normalize(login);
            using AppDbContext db = new();
            User? user = db.Users.FirstOrDefault(u => u.Username == name || u.Email == name);

            if (user == null)
                return FailUnknown(name, password);

            if (user.LockoutEnd is DateTime until && until > Now)
            {
                PasswordHasher.Verify(password, UnknownUserHash.Value);   // aynı süre
                return SignInResult.Fail(LockedMessage(until));
            }

            if (!PasswordHasher.Verify(password, user.PasswordHash))
            {
                user.FailedLoginCount++;
                string message = WrongCredentials;
                if (user.FailedLoginCount >= MaximumFailures)
                {
                    user.FailedLoginCount = 0;
                    user.LockoutEnd = Now + LockDuration;
                    message = LockedMessage(user.LockoutEnd.Value);
                    AuditService.Write("Lockout", "User", user.Id, $"{MaximumFailures} hatalı deneme: hesap {LockDuration.TotalMinutes:0} dk kilitlendi",
                        succeeded: false, userId: user.Id, username: user.Username);
                }
                db.SaveChanges();
                AuditService.Write("SignInFailed", "User", user.Id, "Hatalı parola", succeeded: false, userId: user.Id, username: user.Username);
                return SignInResult.Fail(message);
            }

            if (!user.IsActive)
            {
                AuditService.Write("SignInFailed", "User", user.Id, "Devre dışı hesap", succeeded: false, userId: user.Id, username: user.Username);
                return SignInResult.Fail("Bu hesap devre dışı. Yöneticinize başvurun.");
            }

            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.LastLoginAt = DateTime.UtcNow;
            db.SaveChanges();
            // Zorunlu parola değişikliği veritabanındaki MustChangePassword bayrağından gelir.
            UserSession.Start(user, usesDefaultPassword: false);
            AuditService.Write("SignIn", "User", user.Id, UserSession.MustChangePassword ? "Giriş (parola değişikliği zorunlu)" : "Giriş",
                userId: user.Id, username: user.Username);
            return SignInResult.Ok(user);
        }
        catch (Exception exception)
        {
            AppLog.Error(exception, "Giriş sırasında beklenmeyen hata");
            return SignInResult.Fail(ErrorMessages.From(exception));
        }
    }

    public const string WrongCredentials = "Kullanıcı adı/e-posta veya parola hatalı.";

    private static string LockedMessage(DateTime until) =>
        $"Çok fazla hatalı deneme. Hesap geçici olarak kilitlendi; {Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes))} dakika sonra tekrar deneyin.";

    private SignInResult FailUnknown(string name, string password)
    {
        PasswordHasher.Verify(password, UnknownUserHash.Value);
        lock (Gate)
        {
            if (UnknownNames.Count > 10_000)
                UnknownNames.Clear();       // bellek sınırı
            UnknownNames.TryGetValue(name, out var state);
            if (state.LockedUntil is DateTime until && until > Now)
                return SignInResult.Fail(LockedMessage(until));
            int failures = state.Failures + 1;
            if (failures >= MaximumFailures)
            {
                DateTime locked = Now + LockDuration;
                UnknownNames[name] = (0, locked);
                return SignInResult.Fail(LockedMessage(locked));
            }
            UnknownNames[name] = (failures, null);
        }
        return SignInResult.Fail(WrongCredentials);
    }

    // Testler ve eski çağrılar için: başarısızlıkta BusinessRuleException fırlatır.
    public User SignIn(string login, string password)
    {
        SignInResult result = TrySignIn(login, password);
        return result.User ?? throw new BusinessRuleException(result.Error ?? WrongCredentials);
    }

    // Parola sıfırlama sonrası hesabın kilidi kalkar.
    internal static void ClearFailures(AppDbContext db, int userId)
    {
        if (db.Users.Find(userId) is User user)
        {
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
        }
    }

    public void ChangePassword(string current, string next) => ChangePassword(current, next, next);

    // Ortak parola kuralı (PasswordPolicy) burada da uygulanır; arayüz denetimi tek başına yetmez.
    public void ChangePassword(string current, string next, string confirmation)
    {
        PasswordPolicy.Ensure(next, confirmation);
        using AppDbContext db = new();
        User user = db.Users.Find(UserSession.Current?.Id ?? 0)
            ?? throw new BusinessRuleException("Oturum bulunamadı. Yeniden giriş yapın.");
        if (!PasswordHasher.Verify(current, user.PasswordHash))
        {
            AuditService.Write("PasswordChangeFailed", "User", user.Id, "Mevcut parola hatalı", succeeded: false);
            throw new BusinessRuleException("Mevcut parola hatalı.");
        }
        if (next == current)
            throw new InputValidationException("Yeni parola eskisinden farklı olmalıdır.");
        user.PasswordHash = PasswordHasher.Hash(next);
        user.MustChangePassword = false;
        AuditService.Add(db, "PasswordChanged", "User", user.Id, "Kullanıcı kendi parolasını değiştirdi");
        db.SaveChanges();
        UserSession.PasswordChanged();
    }
}

public sealed record SignInResult(User? User, string? Error)
{
    public bool Succeeded => User != null;
    public static SignInResult Ok(User user) => new(user, null);
    public static SignInResult Fail(string error) => new(null, error);
}
