using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

// Görev yaşam döngüsü: Planlandı → Onaylandı → Devam Ediyor → Tamamlandı (her aşamadan İptal).
// Geçiş kuralları tek yerde tanımlıdır; hem kayıt katmanı (zorunlu denetim) hem arayüz
// (durum listesinde yalnızca geçerli seçenekler) bunu kullanır.
public static class MissionWorkflow
{
    public const string Planned = "Planned";
    public const string Approved = "Approved";
    public const string InProgress = "In Progress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    private static readonly IReadOnlyDictionary<string, string[]> Next = new Dictionary<string, string[]>
    {
        [Planned] = new[] { Approved, Cancelled },
        [Approved] = new[] { InProgress, Planned, Cancelled },
        [InProgress] = new[] { Completed, Cancelled },
        [Completed] = Array.Empty<string>(),
        [Cancelled] = Array.Empty<string>()
    };

    // Yeni görev yalnızca planlı veya onaylı açılabilir: başlamamış görev "tamamlandı" olamaz.
    public static readonly IReadOnlyList<string> InitialStatuses = new[] { Planned, Approved };

    public static bool IsTerminal(string status) => status is Completed or Cancelled;

    public static IReadOnlyList<string> AllowedFrom(string? current) =>
        current == null
            ? InitialStatuses
            : new[] { current }.Concat(Next.TryGetValue(current, out string[]? next) ? next : Array.Empty<string>()).ToList();

    public static bool CanMove(string? from, string to) => AllowedFrom(from).Contains(to);

    public static string Explain(string? from, string to)
    {
        string target = DisplayText.Translate(DisplayText.MissionStatuses, to);
        if (from == null)
            return $"Yeni görev \"{target}\" durumunda açılamaz. Görev önce Planlandı veya Onaylandı olarak kaydedilir.";
        if (IsTerminal(from))
            return "Tamamlanan veya iptal edilen görev değiştirilemez.";
        string source = DisplayText.Translate(DisplayText.MissionStatuses, from);
        string allowed = string.Join(", ", AllowedFrom(from).Skip(1).Select(s => DisplayText.Translate(DisplayText.MissionStatuses, s)));
        return $"\"{source}\" durumundaki görev \"{target}\" durumuna geçirilemez. İzin verilen: {allowed}.";
    }
}

// İHA'nın uçuşa / göreve hazır olup olmadığı. Kural: bakımda, testte veya bakım sonrası hizmete
// alınmayı bekleyen İHA uçamaz; açık bakım kaydı ya da süresi geçmiş bakım da uçuşu engeller.
public sealed record Readiness(bool CanFly, string Reason, IReadOnlyList<string> Warnings)
{
    public static Readiness Ready(IReadOnlyList<string> warnings) => new(true, "Uçuşa hazır", warnings);
    public static Readiness Grounded(string reason) => new(false, reason, Array.Empty<string>());
}

public static class FleetRules
{
    public const double LowBatteryPercent = 20;

    // Uçuşa uygun durumlar. "Bakım Planlandı" uçabilir ama uyarı verir.
    public static readonly IReadOnlyList<string> FlyableStatuses = new[] { "Available", "In Mission", "Maintenance Planned" };

    public static bool IsGroundedStatus(string status) => !FlyableStatuses.Contains(status);

    public static double FlightHours(int droneId, IEnumerable<Flight> flights) =>
        flights.Where(f => f.DroneId == droneId && f.LandingTime.HasValue).Sum(f => f.DurationMinutes) / 60.0;

    // Son tamamlanan bakımda belirlenen bir sonraki bakım eşiği (tarih / uçuş saati).
    public static (DateTime? Date, double? Hours) NextDue(int droneId, IEnumerable<MaintenanceRecord> records)
    {
        MaintenanceRecord? last = records
            .Where(r => r.DroneId == droneId && r.Status == "Completed")
            .OrderByDescending(r => r.CompletedAt ?? r.OpenedAt)
            .FirstOrDefault();
        return (last?.NextDueDate, last?.NextDueFlightHours);
    }

    public static Readiness Evaluate(Drone drone, IEnumerable<MaintenanceRecord> records, double flightHours, DateTime nowLocal)
    {
        List<MaintenanceRecord> list = records.Where(r => r.DroneId == drone.Id).ToList();
        if (IsGroundedStatus(drone.Status))
            return Readiness.Grounded($"İHA \"{DisplayText.Translate(DisplayText.DroneStatuses, drone.Status)}\" durumunda; uçuşa elverişli değil.");
        if (list.FirstOrDefault(r => r.IsOpen) is MaintenanceRecord open)
            return Readiness.Grounded($"Açık bakım kaydı var (Bakım #{open.Id}: {open.Problem}).");

        (DateTime? dueDate, double? dueHours) = NextDue(drone.Id, list);
        if (dueDate is DateTime date && date.Date < nowLocal.Date)
            return Readiness.Grounded($"Periyodik bakım süresi geçti ({date:dd.MM.yyyy}).");
        if (dueHours is double hours && flightHours >= hours)
            return Readiness.Grounded($"Bakım uçuş saati eşiğine ulaşıldı ({flightHours:0.0} / {hours:0.0} sa).");

        List<string> warnings = new();
        if (drone.Status == "Maintenance Planned")
            warnings.Add("İHA için bakım planlandı.");
        if (drone.BatteryLevel < LowBatteryPercent)
            warnings.Add($"Kayıtlı batarya seviyesi düşük (%{drone.BatteryLevel:0}).");
        if (dueDate is DateTime soon && soon.Date <= nowLocal.Date.AddDays(7))
            warnings.Add($"Bakım tarihi yaklaşıyor ({soon:dd.MM.yyyy}).");
        if (dueHours is double limit && flightHours >= limit * 0.9)
            warnings.Add($"Bakım saatine az kaldı ({flightHours:0.0} / {limit:0.0} sa).");
        return Readiness.Ready(warnings);
    }
}

// Görev tarihleri yerel saat olarak (zaman dilimsiz), uçuş ve günlük zamanları UTC olarak saklanır.
// Karşılaştırmalar her zaman bu yardımcılarla aynı zaman tabanına çevrilerek yapılır.
public static class OperationsClock
{
    public static DateTime MissionToUtc(DateTime local) =>
        DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();

    public static DateTime LocalToUtc(DateTime local) =>
        local.Kind == DateTimeKind.Utc ? local : DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();

    // Kalkışın görev penceresine uyması için tolerans: görev başlangıcından en çok 60 dk önce.
    public static readonly TimeSpan EarlyTakeoffTolerance = TimeSpan.FromMinutes(60);

    // Saat farkı/elle giriş için küçük pay: kayıt zamanı "şimdi"den en fazla 5 dk ileride olabilir.
    public static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);
}
