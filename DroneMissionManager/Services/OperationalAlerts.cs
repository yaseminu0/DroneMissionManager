using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

public enum AlertLevel { Info, Warning, Critical }

public sealed record OperationalAlert(AlertLevel Level, string Title, string Detail, string Page, int? RecordId = null);

// Kayıtlardaki dikkat gerektiren durumları bulur. Hiçbir kaydı değiştirmez.
public static class OperationalAlerts
{
    public const double LowBattery = 20;

    public static List<OperationalAlert> Find(DataSnapshot data, DateTime now)
    {
        List<OperationalAlert> alerts = new();

        foreach (Drone drone in data.Drones.Where(d => d.BatteryLevel <= LowBattery))
            alerts.Add(new(drone.BatteryLevel <= 10 ? AlertLevel.Critical : AlertLevel.Warning,
                $"Düşük batarya: %{drone.BatteryLevel:0}", drone.DisplayName, "İHA Yönetimi", drone.Id));

        foreach (Mission mission in data.Missions)
            foreach (string warning in MissionWarnings(mission, data.Missions, now))
                alerts.Add(new(AlertLevel.Warning, warning, mission.Name, "Görev Yönetimi", mission.Id));

        foreach (Flight flight in data.Flights.Where(f =>
                     f.LandingTime == null && now - f.TakeoffTime.ToLocalTime() > TimeSpan.FromHours(24)))
            alerts.Add(new(AlertLevel.Warning, "24 saattir iniş kaydı girilmedi",
                flight.DisplayName, "Uçuş Kayıtları", flight.Id));

        foreach (FlightLog log in data.Logs.Where(l =>
                     l.EventType == "Error" && now - l.RecordedAt.ToLocalTime() <= TimeSpan.FromDays(7)))
            alerts.Add(new(AlertLevel.Warning, "Son 7 günde hata kaydı",
                log.Message, "Uçuş Günlükleri", log.Id));

        return alerts.OrderByDescending(alert => alert.Level).ToList();
    }

    // Görev ekranında ve bildirimlerde aynı denetim kullanılır.
    public static IEnumerable<string> MissionWarnings(
        Mission mission, IEnumerable<Mission> missions, DateTime now)
    {
        if (!mission.IsOpen)
            yield break;

        if (mission.PlannedEndDate < now)
            yield return "Bitiş tarihi geçti, görev hâlâ açık";
        if (mission.DroneId == null)
            yield return "Göreve İHA atanmadı";
        if (mission.Drone?.IsInMaintenance == true)
            yield return "Atanan İHA bakımda";

        if (mission.FindConflict(missions) is Mission conflict)
            yield return $"Aynı İHA aynı saatte başka görevde: {conflict.Name}";
    }
}
