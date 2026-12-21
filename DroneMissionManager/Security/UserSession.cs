using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Security;

public enum AppArea { Drones, Missions, Flights, FlightLogs, Users }

// Hangi rol hangi kayıtları değiştirebilir? Kayıt silme yalnızca yöneticiye açıktır.
public static class AccessPolicy
{
    private static readonly IReadOnlyDictionary<string, AppArea[]> Editable = new Dictionary<string, AppArea[]>
    {
        [User.Admin] = Enum.GetValues<AppArea>(),
        [User.Operator] = new[] { AppArea.Missions, AppArea.Flights, AppArea.FlightLogs },
        [User.Technician] = new[] { AppArea.Drones, AppArea.FlightLogs }
    };

    public static bool CanEdit(string role, AppArea area) =>
        Editable.TryGetValue(role, out AppArea[]? areas) && areas.Contains(area);

    public static bool CanDelete(string role, AppArea area) => role == User.Admin && CanEdit(role, area);
}

// Oturum açan kullanıcı. Yetki hem ekranda hem de Repository katmanında denetlenir.
public static class UserSession
{
    public static User? Current { get; private set; }
    public static bool UsesDefaultPassword { get; private set; }

    public static bool IsAdmin => Current?.Role == User.Admin;

    public static void Start(User? user, bool usesDefaultPassword)
    {
        Current = user;
        UsesDefaultPassword = usesDefaultPassword;
    }

    public static void End() => Start(null, false);

    public static void PasswordChanged() => UsesDefaultPassword = false;

    public static bool CanEdit(AppArea area) => Current != null && AccessPolicy.CanEdit(Current.Role, area);

    public static bool CanDelete(AppArea area) => Current != null && AccessPolicy.CanDelete(Current.Role, area);

    public static void DemandEdit(AppArea area) => Demand(CanEdit(area));

    public static void DemandDelete(AppArea area) => Demand(CanDelete(area));

    private static void Demand(bool allowed)
    {
        if (!allowed)
            throw new BusinessRuleException(Current == null
                ? "Bu işlem için oturum açmalısınız."
                : $"Bu işlem için yetkiniz yok (rolünüz: {DisplayText.Translate(DisplayText.Roles, Current.Role)}).");
    }
}
