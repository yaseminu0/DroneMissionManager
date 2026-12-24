using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

// Denetim kaydının Türkçe gösterimi.
public static class AuditText
{
    private static readonly IReadOnlyDictionary<string, string> Actions = new Dictionary<string, string>
    {
        ["Create"] = "Ekleme", ["Update"] = "Güncelleme", ["Delete"] = "Silme", ["Import"] = "İçe aktarma",
        ["SignIn"] = "Giriş", ["SignInFailed"] = "Hatalı giriş", ["SignOut"] = "Çıkış", ["Lockout"] = "Hesap kilidi",
        ["Unlock"] = "Kilit açma", ["PasswordChanged"] = "Parola değişikliği", ["PasswordChangeFailed"] = "Parola değiştirilemedi",
        ["PasswordReset"] = "Parola sıfırlama", ["Denied"] = "Yetkisiz deneme"
    };

    private static readonly IReadOnlyDictionary<string, string> Entities = new Dictionary<string, string>
    {
        ["Drone"] = "İHA", ["Drones"] = "İHA", ["Mission"] = "Görev", ["Missions"] = "Görev", ["Flight"] = "Uçuş", ["Flights"] = "Uçuş",
        ["FlightLog"] = "Günlük", ["FlightLogs"] = "Günlük", ["User"] = "Kullanıcı", ["Users"] = "Kullanıcı",
        ["MaintenanceRecord"] = "Bakım", ["Maintenance"] = "Bakım", ["Audit"] = "Denetim"
    };

    public static string Action(string code) => Actions.GetValueOrDefault(code, code);
    public static string Entity(string code) => Entities.GetValueOrDefault(code, code);

    public static AuditRow Row(AuditEntry a) => new(
        (int)Math.Min(a.Id, int.MaxValue), a.At.ToLocalTime(), a.Username.Length > 0 ? a.Username : "—",
        Action(a.Action), Entity(a.Entity), a.EntityId is int id ? $"#{id}" : "", a.Summary,
        a.Succeeded ? "Başarılı" : "Başarısız");
}
