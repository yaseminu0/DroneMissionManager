using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

public sealed record TrendPoint(DateTime Start, double Value);

// Zaman içindeki değişim; yalnızca kayıtlı uçuş ve görevlerden hesaplanır.
public static class Trends
{
    public static List<TrendPoint> WeeklyFlights(DataSnapshot data, int weeks, DateTime today) =>
        Weekly(data.Flights.Select(f => (f.TakeoffTime.ToLocalTime(), 1.0)), weeks, today);

    public static List<TrendPoint> WeeklyMinutes(DataSnapshot data, int weeks, DateTime today) =>
        Weekly(data.Flights.Where(f => f.LandingTime.HasValue)
            .Select(f => (f.TakeoffTime.ToLocalTime(), f.DurationMinutes)), weeks, today);

    public static List<TrendPoint> WeeklyMissions(DataSnapshot data, int weeks, DateTime today) =>
        Weekly(data.Missions.Select(m => (m.PlannedStartDate, 1.0)), weeks, today);

    // Kaydı olmayan haftalar atlanmaz, 0 olarak görünür.
    private static List<TrendPoint> Weekly(
        IEnumerable<(DateTime Date, double Value)> items, int weeks, DateTime today)
    {
        DateTime currentWeek = WeekStart(today);
        Dictionary<DateTime, double> totals = items
            .GroupBy(item => WeekStart(item.Date))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Value));

        return Enumerable.Range(0, weeks)
            .Select(i => currentWeek.AddDays(-7 * (weeks - 1 - i)))
            .Select(week => new TrendPoint(week, totals.GetValueOrDefault(week)))
            .ToList();
    }

    // Hafta pazartesi başlar.
    private static DateTime WeekStart(DateTime date) =>
        date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
