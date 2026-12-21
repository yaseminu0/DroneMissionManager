using DroneMissionManager.Common;

namespace DroneMissionManager.Services;

public static class Statistics
{
    public static int ActiveDrones(DataSnapshot data) => data.Drones.Count(d => !d.IsInMaintenance);

    public static int MissionsWithStatus(DataSnapshot data, string status) =>
        data.Missions.Count(m => m.Status == status);

    // Tamamlanmamış her görev: bekleyen, süren ve iptal edilen.
    public static int IncompleteMissions(DataSnapshot data) => data.Missions.Count(m => m.Status != "Completed");

    public static double TotalFlightMinutes(DataSnapshot data) =>
        data.Flights.Where(f => f.LandingTime.HasValue).Sum(f => f.DurationMinutes);

    // Grafikler için: Türkçe durum adı -> kayıt sayısı.
    public static Dictionary<string, int> CountByStatus(
        IEnumerable<string> statuses, IReadOnlyDictionary<string, string> names) =>
        statuses.GroupBy(s => DisplayText.Translate(names, s))
                .ToDictionary(g => g.Key, g => g.Count());
}
