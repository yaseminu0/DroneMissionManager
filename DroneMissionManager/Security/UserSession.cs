using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Security;

public enum AppArea { Drones, Missions, Flights, FlightLogs, Maintenance, Users, Audit }

// Hangi rol hangi kayıtları görebilir, değiştirebilir, silebilir? Kayıt silme yalnızca yöneticiye
// açıktır. Denetim kaydı yalnızca eklenir: hiçbir rol düzenleyemez veya silemez.
public static class AccessPolicy
{
    private static readonly AppArea[] Operations =
        { AppArea.Drones, AppArea.Missions, AppArea.Flights, AppArea.FlightLogs, AppArea.Maintenance };

    private static readonly IReadOnlyDictionary<string, AppArea[]> Viewable = new Dictionary<string, AppArea[]>
    {
        [User.Admin] = Enum.GetValues<AppArea>(),
        [User.Operator] = Operations,
        [User.Technician] = Operations
    };

    private static readonly IReadOnlyDictionary<string, AppArea[]> Editable = new Dictionary<string, AppArea[]>
    {
        [User.Admin] = Enum.GetValues<AppArea>().Where(area => area != AppArea.Audit).ToArray(),
        [User.Operator] = new[] { AppArea.Missions, AppArea.Flights, AppArea.FlightLogs },
        [User.Technician] = new[] { AppArea.Drones, AppArea.FlightLogs, AppArea.Maintenance }
    };

    public static bool CanView(string role, AppArea area) =>
        Viewable.TryGetValue(role, out AppArea[]? areas) && areas.Contains(area);

    public static bool CanEdit(string role, AppArea area) =>
        Editable.TryGetValue(role, out AppArea[]? areas) && areas.Contains(area);

    public static bool CanDelete(string role, AppArea area) => role == User.Admin && CanEdit(role, area);
}

// Oturumdaki kullanıcının parola özeti içermeyen kopyası. Arayüz ve servisler yalnızca bunu görür.
public sealed record SessionUser(int Id, string Username, string FullName, string Email, string Role)
{
    public string DisplayName => $"{FullName} ({Username})";

    public static SessionUser From(User user) => new(user.Id, user.Username, user.FullName, user.Email, user.Role);
}

// Oturum açan kullanıcı. Yetki hem ekranda hem de Repository/servis katmanında denetlenir.
// Her veri işleminde hesap veritabanından yeniden okunur: hesap devre dışı bırakılırsa oturum
// biter, rolü değişirse yeni yetkiler hemen geçerli olur.
public static class UserSession
{
    private static readonly object Gate = new();
    private static volatile SessionUser? current;
    private static DateTime lastCheck;

    // Aynı saniyede art arda gelen işlemler için veritabanını tekrar tekrar sorgulamaz.
    private static readonly TimeSpan RecheckInterval = TimeSpan.FromSeconds(2);

    public static SessionUser? Current => current;
    public static bool UsesDefaultPassword { get; private set; }
    public static bool MustChangePassword { get; private set; }
    public static bool IsAdmin => current?.Role == User.Admin;

    // Oturum devre dışı bırakma / rol değişikliği nedeniyle sonlandıysa nedeni.
    public static string? EndReason { get; private set; }

    public static event Action? Ended;

    public static void Start(User? user, bool usesDefaultPassword)
    {
        lock (Gate)
        {
            current = user == null ? null : SessionUser.From(user);
            UsesDefaultPassword = usesDefaultPassword;
            MustChangePassword = usesDefaultPassword || user?.MustChangePassword == true;
            EndReason = null;
            lastCheck = DateTime.UtcNow;
        }
    }

    public static void End() => Start(null, false);

    public static void PasswordChanged()
    {
        UsesDefaultPassword = false;
        MustChangePassword = false;
    }

    public static bool CanView(AppArea area) => current is SessionUser user && AccessPolicy.CanView(user.Role, area);
    public static bool CanEdit(AppArea area) => current is SessionUser user && !MustChangePassword && AccessPolicy.CanEdit(user.Role, area);
    public static bool CanDelete(AppArea area) => current is SessionUser user && !MustChangePassword && AccessPolicy.CanDelete(user.Role, area);

    public static void DemandView(AppArea area) { Revalidate(); Demand(CanView(area), area, "görüntüleme"); }
    public static void DemandEdit(AppArea area) { Revalidate(); Demand(CanEdit(area), area, "kaydetme"); }
    public static void DemandDelete(AppArea area) { Revalidate(); Demand(CanDelete(area), area, "silme"); }

    // Hesabı veritabanından yeniden okur. Hesap silinmiş/devre dışıysa oturum biter.
    public static void Revalidate(bool force = false)
    {
        SessionUser? user = current;
        if (user == null || (!force && DateTime.UtcNow - lastCheck < RecheckInterval))
            return;

        User? stored;
        using (AppDbContext db = new())
            stored = db.Users.AsNoTracking().FirstOrDefault(u => u.Id == user.Id);
        lastCheck = DateTime.UtcNow;

        if (stored == null || !stored.IsActive)
        {
            Terminate("Hesabınız devre dışı bırakıldı. Oturum kapatıldı.");
            throw new BusinessRuleException("Hesabınız devre dışı bırakıldı. Oturum kapatıldı.");
        }
        if (stored.Role != user.Role || stored.FullName != user.FullName || stored.Email != user.Email || stored.Username != user.Username)
        {
            lock (Gate)
                current = SessionUser.From(stored);
            if (stored.Role != user.Role)
                SessionJournal.Info($"Rol değişikliği oturuma uygulandı: {DisplayText.Translate(DisplayText.Roles, stored.Role)}.");
        }
    }

    private static void Terminate(string reason)
    {
        lock (Gate)
        {
            if (current == null)
                return;
            current = null;
            EndReason = reason;
        }
        SessionJournal.Warning(reason);
        Ended?.Invoke();
    }

    private static void Demand(bool allowed, AppArea area, string action)
    {
        if (allowed)
            return;
        SessionUser? user = current;
        string message = user == null
            ? "Bu işlem için oturum açmalısınız."
            : MustChangePassword
                ? "Devam etmeden önce parolanızı değiştirmelisiniz."
                : $"Bu işlem için yetkiniz yok (rolünüz: {DisplayText.Translate(DisplayText.Roles, user.Role)}).";
        AuditService.Write("Denied", area.ToString(), null, $"Yetkisiz {action} girişimi", succeeded: false);
        throw new BusinessRuleException(message);
    }
}
