using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

// Tabloda ve raporlarda gösterilen satırlar (Türkçe değerler, yerel saat).
public interface IRow
{
    int Id { get; }
}

public sealed record DroneRow(int Id, string Model, string SerialNumber, double Battery, string Status) : IRow
{
    // İHA sayfasında uçuş kayıtlarından hesaplanır; raporlarda kullanılmaz.
    public int FlightCount { get; init; }
    public double FlightHours { get; init; }
    public DateTime? LastFlight { get; init; }
    public double? CleanLogPercent { get; init; }   // uyarı/hata olmayan günlük oranı
    public string LastFlightText => LastFlight?.ToString("dd.MM.yyyy") ?? "Yok";

    public static DroneRow From(Drone d) => new(
        d.Id, d.Model, d.SerialNumber, d.BatteryLevel,
        DisplayText.Translate(DisplayText.DroneStatuses, d.Status));
}

public sealed record MissionRow(
    int Id, string Name, string Location, string Drone, DateTime Start, DateTime End,
    string Status, string Description) : IRow
{
    public static MissionRow From(Mission m) => new(
        m.Id, m.Name, m.Location, m.Drone?.DisplayName ?? "Atanmadı",
        m.PlannedStartDate, m.PlannedEndDate,
        DisplayText.Translate(DisplayText.MissionStatuses, m.Status), m.Description)
    {
        Priority = MissionTiming.Priority(m, DateTime.Now),
        Elapsed = MissionTiming.ElapsedPercent(m, DateTime.Now)
    };

    // Plan tarihlerinden hesaplanır (bkz. MissionTiming).
    public string Priority { get; init; } = MissionTiming.None;
    public double? Elapsed { get; init; }
}

public sealed record FlightRow(
    int Id, string Drone, string Mission, DateTime Takeoff, DateTime? Landing,
    double Minutes, string Notes) : IRow
{
    public const string Landed = "İniş yaptı";
    public const string InAir = "İniş bekliyor";

    public string State => Landing == null ? InAir : Landed;

    public static FlightRow From(Flight f) => new(
        f.Id, f.Drone?.DisplayName ?? "-", f.Mission?.Name ?? "Göreve atanmamış",
        f.TakeoffTime.ToLocalTime(), f.LandingTime?.ToLocalTime(),
        Math.Round(f.DurationMinutes, 1), f.Notes);
}

public sealed record LogRow(
    int Id, DateTime RecordedAt, string EventType, int FlightId, string Drone, string Message) : IRow
{
    public static LogRow From(FlightLog log) => new(
        log.Id, log.RecordedAt.ToLocalTime(),
        DisplayText.Translate(DisplayText.EventTypes, log.EventType),
        log.FlightId, log.Flight?.Drone?.DisplayName ?? "-", log.Message);
}

public sealed record DurationRow(string Drone, int FlightCount, double TotalMinutes, string Total);

public sealed record UserRow(
    int Id, string Username, string FullName, string Email, string Role, string State, DateTime? LastLogin) : IRow
{
    public static UserRow From(User u) => new(
        u.Id, u.Username, u.FullName, u.Email, DisplayText.Translate(DisplayText.Roles, u.Role),
        u.IsActive ? "Etkin" : "Devre dışı", u.LastLoginAt?.ToLocalTime());
}

public sealed record ColumnSpec(string Field, string Caption, bool IsDate = false);

public static class Columns
{
    public static readonly ColumnSpec[] Drones =
    {
        new(nameof(DroneRow.Model), "Model"), new(nameof(DroneRow.SerialNumber), "Seri Numarası"),
        new(nameof(DroneRow.Battery), "Batarya (%)"), new(nameof(DroneRow.Status), "Durum")
    };

    public static readonly ColumnSpec[] Missions =
    {
        new(nameof(MissionRow.Name), "Görev Adı"), new(nameof(MissionRow.Location), "Konum"),
        new(nameof(MissionRow.Drone), "İHA"), new(nameof(MissionRow.Start), "Başlangıç", true),
        new(nameof(MissionRow.End), "Bitiş", true), new(nameof(MissionRow.Status), "Durum"),
        new(nameof(MissionRow.Description), "Açıklama")
    };

    public static readonly ColumnSpec[] Flights =
    {
        new(nameof(FlightRow.Id), "Uçuş No"), new(nameof(FlightRow.Drone), "İHA"),
        new(nameof(FlightRow.Mission), "Görev"), new(nameof(FlightRow.Takeoff), "Kalkış", true),
        new(nameof(FlightRow.Landing), "İniş", true), new(nameof(FlightRow.Minutes), "Süre (dk)"),
        new(nameof(FlightRow.Notes), "Notlar")
    };

    public static readonly ColumnSpec[] Logs =
    {
        new(nameof(LogRow.RecordedAt), "Tarih", true), new(nameof(LogRow.EventType), "Olay Türü"),
        new(nameof(LogRow.FlightId), "Uçuş No"), new(nameof(LogRow.Drone), "İHA"),
        new(nameof(LogRow.Message), "Açıklama")
    };

    public static readonly ColumnSpec[] Durations =
    {
        new(nameof(DurationRow.Drone), "İHA"), new(nameof(DurationRow.FlightCount), "Uçuş Sayısı"),
        new(nameof(DurationRow.TotalMinutes), "Toplam (dk)"), new(nameof(DurationRow.Total), "Toplam Süre")
    };
}
