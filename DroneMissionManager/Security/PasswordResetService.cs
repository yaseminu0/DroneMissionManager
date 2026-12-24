using System.Diagnostics;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Security;

// E-postayla parola sıfırlama, üç aşamada:
//   1) RequestCode   : e-postaya 6 haneli kod gönderilir.
//   2) VerifyCode    : kod doğrulanınca 5 dakikalık "doğrulanmış sıfırlama oturumu" açılır;
//                      arayüze yalnızca bu oturumun gizli anahtarı (token) verilir.
//   3) ResetPassword : parola yalnızca geçerli ve süresi dolmamış bir token ile değiştirilir.
// Süre, bekleme, istek ve deneme sınırları burada uygulanır; arayüz yalnızca gösterir.
//
// Kodlar, sayaçlar ve oturumlar yalnızca BELLEKTE tutulur (veritabanı şeması değişmez).
// Uygulama yeniden başlatılınca hepsi silinir: bekleyen kodlar geçersizleşir, fakat istek
// sayaçları ve bekleme süreleri de sıfırlanır. Bu sınırlar yeniden başlatmaya karşı kalıcı değildir.
public sealed class PasswordResetService
{
    public const int CodeLength = 6;
    public const int MaximumAttempts = 5;
    public const int MaximumRequests = 3;
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendDelay = TimeSpan.FromSeconds(120);
    public static readonly TimeSpan RequestWindow = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(5);

    public const string SentMessage =
        "6 haneli doğrulama kodu e-posta adresinize gönderildi. Gelen kutunuzu ve istenmeyen klasörünü kontrol edin.";

    public const string UnknownEmailMessage = "Bu e-posta adresiyle kayıtlı bir hesap bulunamadı.";
    public const string InactiveAccountMessage = "Bu hesap pasif durumda; parola sıfırlanamaz. Yöneticinize başvurun.";

    // Bir e-posta adresinin sıfırlama durumu: son istekler, son gönderim ve geçerli kod.
    private sealed class Ticket
    {
        public List<DateTimeOffset> Requests { get; } = new();
        public DateTimeOffset? LastSent { get; set; }
        public Guid Current { get; set; }
        public PendingCode? Code { get; set; }
    }

    // Kod yalnızca kayıtlı ve etkin bir hesap için üretilir; düz kod değil, tuzlu HMAC özeti saklanır.
    private sealed class PendingCode
    {
        public required int? UserId { get; init; }
        public required byte[] Salt { get; init; }
        public required byte[] Hash { get; init; }
        public required DateTimeOffset ExpiresAt { get; init; }
        public int Attempts { get; set; }
    }

    private sealed record VerifiedSession(int UserId, string Email, DateTimeOffset ExpiresAt);

    // Kod özeti için anahtar: her açılışta rastgele üretilir ve hiçbir yere yazılmaz.
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
    private static readonly object Gate = new();
    private static readonly Dictionary<string, Ticket> Tickets = new();
    private static readonly Dictionary<string, VerifiedSession> Sessions = new();

    private readonly TimeProvider clock;
    private readonly IResetCodeSender sender;

    public PasswordResetService() : this(TimeProvider.System, new SmtpResetCodeSender()) { }

    // Testler sahte saat ve sahte gönderici verebilir.
    public PasswordResetService(TimeProvider clock, IResetCodeSender sender)
    {
        this.clock = clock;
        this.sender = sender;
    }

    public static bool IsAvailable => EmailService.IsConfigured;

    public static string Normalize(string? email) => User.Normalize(email);

    public static bool IsValidEmail(string? email)
    {
        string text = Normalize(email);
        if (text.Length is < 6 or > 254 || text.Contains(' ') || text.Count(c => c == '@') != 1)
            return false;
        int at = text.IndexOf('@');
        string domain = text[(at + 1)..];
        return at > 0 && domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.') &&
               MailAddress.TryCreate(text, out MailAddress? address) && address.Address == text;
    }

    // "yasemin@gmail.com" -> "y•••@g•••.com"
    public static string MaskEmail(string? email)
    {
        string text = Normalize(email);
        int at = text.IndexOf('@');
        if (at <= 0)
            return "•••";
        string local = text[..at], domain = text[(at + 1)..];
        int dot = domain.LastIndexOf('.');
        string host = dot > 0 ? domain[..dot] : domain, suffix = dot > 0 ? domain[dot..] : "";
        return $"{local[0]}•••@{(host.Length > 0 ? host[0] : '•')}•••{suffix}";
    }

    // ---- 1) Kod isteme ve yeniden gönderme -------------------------------------------------

    public ResetResult RequestCode(string? email)
    {
        string address = Normalize(email);
        if (!IsValidEmail(address))
            return ResetResult.Fail("Geçerli bir e-posta adresi yazın (ör. ad@kurum.com).");
        if (!sender.IsConfigured)
            return ResetResult.Fail("E-posta sunucusu (SMTP) bu bilgisayarda tanımlı değil; kod gönderilemez. " +
                                    "Yöneticiniz Kullanıcı Yönetimi sayfasından size yeni parola verebilir.");

        // Adres önce veritabanında aranır: kayıtlı değilse ya da hesap pasifse kod üretilmez,
        // kullanıcıya bu açıkça söylenir (bilinçli tercih: hesabın var olup olmadığı görünür).
        User? user;
        try
        {
            using AppDbContext db = new();
            user = db.Users.FirstOrDefault(u => u.Email.ToLower() == address);
        }
        catch (Exception exception)
        {
            Log(exception, "Parola sıfırlama: kullanıcı aranamadı");
            return ResetResult.Fail("Hesap kontrol edilemedi. " + ErrorMessages.From(exception));
        }
        if (user == null)
            return ResetResult.Fail(UnknownEmailMessage);
        if (!user.IsActive)
            return ResetResult.Fail(InactiveAccountMessage);

        DateTimeOffset now = clock.GetUtcNow();
        Guid request = Guid.NewGuid();
        lock (Gate)
        {
            Ticket ticket = TicketFor(address);
            ticket.Requests.RemoveAll(time => now - time >= RequestWindow);
            if (ticket.LastSent is DateTimeOffset last && now - last < ResendDelay)
            {
                TimeSpan wait = ResendDelay - (now - last);
                return ResetResult.Fail($"Yeni kod için {Seconds(wait)} saniye bekleyin.") with { RetryAfter = wait };
            }
            if (ticket.Requests.Count >= MaximumRequests)
            {
                TimeSpan wait = ticket.Requests.Min() + RequestWindow - now;
                return ResetResult.Fail(
                    $"Kısa sürede çok fazla kod istendi. {Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes))} dakika sonra tekrar deneyin.")
                    with { RetryAfter = wait };
            }
            ticket.Requests.Add(now);
            ticket.Current = request;
            ticket.Code = null;                 // yeni istek eski kodu geçersiz kılar
            RemoveSessions(address);            // ve önceki doğrulanmış oturumları kapatır
        }

        try
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            byte[] hash = HashCode(salt, code);
            sender.Send(user.Email, user.FullName, code);

            lock (Gate)
            {
                Ticket ticket = TicketFor(address);
                if (ticket.Current == request)              // arada daha yeni bir istek yoksa
                {
                    ticket.Code = new PendingCode
                    {
                        UserId = user.Id, Salt = salt, Hash = hash, ExpiresAt = now + CodeLifetime
                    };
                    ticket.LastSent = now;
                }
            }
            return ResetResult.Ok(SentMessage) with
            {
                MaskedEmail = MaskEmail(address), RetryAfter = ResendDelay, ExpiresAt = now + CodeLifetime
            };
        }
        catch (Exception exception)
        {
            // Kod ve parola günlüğe yazılmaz; yalnızca hata türü ve SMTP durum kodu yazılır.
            Log(exception, "Parola sıfırlama kodu gönderilemedi");
            return ResetResult.Fail(exception is SmtpException
                ? "Doğrulama kodu e-postayla gönderilemedi. " + ErrorMessages.From(exception)
                : ErrorMessages.From(exception));
        }
    }

    // ---- 2) Kodu doğrulama --------------------------------------------------------------

    public ResetResult VerifyCode(string? email, string? code)
    {
        string address = Normalize(email);
        string value = (code ?? "").Trim();
        if (value.Length != CodeLength || !value.All(char.IsAsciiDigit))
            return ResetResult.Fail($"Kod {CodeLength} rakamdan oluşur.");

        DateTimeOffset now = clock.GetUtcNow();
        lock (Gate)
        {
            if (!Tickets.TryGetValue(address, out Ticket? ticket) || ticket.Code is not PendingCode pending)
                return ResetResult.NewCodeNeeded("Geçerli bir kod yok. Yeni kod isteyin.");
            if (now >= pending.ExpiresAt)
            {
                ticket.Code = null;
                return ResetResult.NewCodeNeeded("Kodun süresi doldu (10 dakika). Yeni kod isteyin.");
            }

            bool matches = CryptographicOperations.FixedTimeEquals(HashCode(pending.Salt, value), pending.Hash);
            if (!matches || pending.UserId is not int userId)
            {
                pending.Attempts++;
                if (pending.Attempts >= MaximumAttempts)
                {
                    ticket.Code = null;
                    return ResetResult.NewCodeNeeded("Çok fazla hatalı deneme. Bu kod iptal edildi; yeni kod isteyin.");
                }
                return ResetResult.Fail($"Kod hatalı. Kalan deneme hakkı: {MaximumAttempts - pending.Attempts}.");
            }

            ticket.Code = null;                 // kod tek kullanımlıktır
            RemoveSessions(address);
            string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            Sessions[TokenKey(token)] = new VerifiedSession(userId, address, now + SessionLifetime);
            return ResetResult.Ok("Kod doğrulandı. Yeni parolanızı belirleyin.") with
            {
                SessionToken = token, ExpiresAt = now + SessionLifetime
            };
        }
    }

    // ---- 3) Yeni parola -----------------------------------------------------------------

    public ResetResult ResetPassword(string? sessionToken, string? newPassword, string? confirmation)
    {
        if (string.IsNullOrEmpty(sessionToken))
            return ResetResult.NewCodeNeeded("Doğrulama yapılmadı. Önce e-postadaki kodu doğrulayın.");

        string key = TokenKey(sessionToken);
        DateTimeOffset now = clock.GetUtcNow();
        VerifiedSession? session;
        lock (Gate)
        {
            if (!Sessions.TryGetValue(key, out session))
                return ResetResult.NewCodeNeeded("Doğrulama oturumu bulunamadı. Kodu yeniden isteyip doğrulayın.");
            if (now >= session.ExpiresAt)
            {
                Sessions.Remove(key);
                return ResetResult.NewCodeNeeded("Doğrulama oturumunun süresi doldu (5 dakika). Yeni kod isteyin.");
            }
        }

        // Parola kuralı arayüzden bağımsız olarak burada da uygulanır. Hatalı parolada
        // oturum kapanmaz; kullanıcı süre dolana kadar düzeltip yeniden deneyebilir.
        if (PasswordPolicy.FirstProblem(newPassword, confirmation) is string problem)
            return ResetResult.Fail(problem);

        lock (Gate)
        {
            // Oturum kullanılmadan önce sahiplenilir: aynı token ikinci kez kullanılamaz.
            if (!Sessions.Remove(key))
                return ResetResult.NewCodeNeeded("Doğrulama oturumu bulunamadı. Kodu yeniden isteyip doğrulayın.");
        }

        try
        {
            using AppDbContext db = new();
            User? user = db.Users.Find(session.UserId);
            if (user == null || !user.IsActive || user.Email != session.Email)
                return ResetResult.NewCodeNeeded("Hesap bulunamadı veya devre dışı. Yöneticinize başvurun.");
            if (newPassword == AuthenticationService.DefaultPassword)
            {
                lock (Gate)
                    Sessions[key] = session;     // kural hatası oturumu tüketmez
                return ResetResult.Fail("Varsayılan parola kullanılamaz. Yeni bir parola belirleyin.");
            }
            user.PasswordHash = PasswordHasher.Hash(newPassword!);
            user.MustChangePassword = false;
            AuthenticationService.ClearFailures(db, user.Id);       // hesabın giriş kilidi kalkar
            Services.AuditService.Add(db, "PasswordReset", "User", user.Id, "Parola e-posta doğrulamasıyla sıfırlandı");
            db.SaveChanges();
        }
        catch (Exception exception)
        {
            lock (Gate)
            {
                if (clock.GetUtcNow() < session.ExpiresAt)
                    Sessions[key] = session;     // veritabanı hatasında oturum geri verilir
            }
            Log(exception, "Parola sıfırlama kaydedilemedi");
            return ResetResult.Fail(ErrorMessages.From(exception));
        }

        lock (Gate)
            Tickets.Remove(session.Email);
        SessionJournal.Info($"Parola e-postayla sıfırlandı (kullanıcı #{session.UserId}).");
        return ResetResult.Ok("Parolanız güncellendi. Yeni parolanızla giriş yapabilirsiniz.");
    }

    // ---- Yardımcılar --------------------------------------------------------------------

    private static Ticket TicketFor(string address)
    {
        if (!Tickets.TryGetValue(address, out Ticket? ticket))
            Tickets[address] = ticket = new Ticket();
        return ticket;
    }

    private static void RemoveSessions(string address)
    {
        foreach (string key in Sessions.Where(item => item.Value.Email == address).Select(item => item.Key).ToList())
            Sessions.Remove(key);
    }

    // Kod, açılışta üretilen gizli anahtarla HMAC-SHA256 özeti olarak tutulur.
    private static byte[] HashCode(byte[] salt, string code)
    {
        byte[] data = salt.Concat(Encoding.ASCII.GetBytes(code)).ToArray();
        return HMACSHA256.HashData(Key, data);
    }

    // Token sözlükte açık hâliyle değil, özetiyle anahtar olarak tutulur.
    private static string TokenKey(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static int Seconds(TimeSpan span) => Math.Max(1, (int)Math.Ceiling(span.TotalSeconds));

    private static void Log(Exception exception, string what)
    {
        string detail = exception is SmtpException smtp
            ? $"{exception.GetType().Name}, SMTP durum kodu: {smtp.StatusCode}"
            : exception.GetType().Name;
        Debug.WriteLine($"{what}: {detail}");
        SessionJournal.Error($"{what} ({detail}).");
    }
}

// Kodun kullanıcıya nasıl ulaştırılacağı. Uygulama SMTP kullanır; testler sahte gönderici verir.
public interface IResetCodeSender
{
    bool IsConfigured { get; }
    void Send(string email, string fullName, string code);
}

public sealed class SmtpResetCodeSender : IResetCodeSender
{
    public bool IsConfigured => EmailService.IsConfigured;

    public void Send(string email, string fullName, string code)
    {
        SmtpSettings settings = SmtpSettings.FromEnvironment()
            ?? throw new BusinessRuleException("E-posta sunucusu (SMTP) yapılandırılmamış.");
        new EmailService(settings).Send(email, "DroneMissionManager parola sıfırlama kodu",
            $"Merhaba {fullName},\n\nParola sıfırlama kodunuz: {code}\n\n" +
            $"Kod {PasswordResetService.CodeLifetime.TotalMinutes:0} dakika geçerlidir ve yalnızca bir kez kullanılabilir.\n" +
            "Bu isteği siz yapmadıysanız bu e-postayı dikkate almayın; parolanız değişmez.\n\nDroneMissionManager");
    }
}

public sealed record ResetResult(bool Succeeded, string Message)
{
    public string? MaskedEmail { get; init; }
    public string? SessionToken { get; init; }
    public TimeSpan? RetryAfter { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
    // Kod veya doğrulama oturumu artık kullanılamaz; kullanıcı yeni kod istemelidir.
    public bool RequiresNewCode { get; init; }

    public static ResetResult Ok(string message) => new(true, message);
    public static ResetResult Fail(string message) => new(false, message);
    public static ResetResult NewCodeNeeded(string message) => new(false, message) { RequiresNewCode = true };
}
