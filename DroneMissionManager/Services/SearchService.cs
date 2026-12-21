using System.Globalization;

namespace DroneMissionManager.Services;

public sealed record SearchResult(string Type, string Title, string Detail, string Status, string Page, int Id);

// Dört kayıt türünde birden arama yapar.
public static class SearchService
{
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    public static List<SearchResult> Find(DataSnapshot data, string text)
    {
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return new();

        return All(data)
            .Where(result => words.All(word =>
                Contains(result.Title, word) || Contains(result.Detail, word) || Contains(result.Status, word)))
            .ToList();
    }

    private static bool Contains(string source, string word) =>
        Turkish.IndexOf(source, word, CompareOptions.IgnoreCase) >= 0;

    private static IEnumerable<SearchResult> All(DataSnapshot data)
    {
        foreach (DroneRow row in data.Drones.Select(DroneRow.From))
            yield return new("İHA", row.Model, $"{row.SerialNumber} · Batarya %{row.Battery:0}",
                row.Status, "İHA Yönetimi", row.Id);

        foreach (MissionRow row in data.Missions.Select(MissionRow.From))
            yield return new("Görev", row.Name, $"{row.Location} · {row.Drone} · {row.Description}",
                row.Status, "Görev Yönetimi", row.Id);

        foreach (FlightRow row in data.Flights.Select(FlightRow.From))
            yield return new("Uçuş", $"Uçuş #{row.Id} · {row.Drone}",
                $"{row.Takeoff:dd.MM.yyyy HH:mm} · {row.Mission} · {row.Notes}",
                row.State, "Uçuş Kayıtları", row.Id);

        foreach (LogRow row in data.Logs.Select(LogRow.From))
            yield return new("Günlük", row.Message,
                $"Uçuş #{row.FlightId} · {row.Drone} · {row.RecordedAt:dd.MM.yyyy HH:mm}",
                row.EventType, "Uçuş Günlükleri", row.Id);
    }
}
