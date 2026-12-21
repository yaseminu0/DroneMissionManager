using System.Collections;
using DroneMissionManager.Common;

namespace DroneMissionManager.Services.Reports;

// Raporun başındaki özet kutularında gösterilen bilgi.
public sealed record ReportFact(string Label, string Value);

// Her rapor aynı soyut sınıftan türer (kalıtım ve çok biçimlilik).
public abstract class Report
{
    public abstract string Title { get; }
    public abstract IReadOnlyList<ColumnSpec> ColumnSpecs { get; }
    public abstract IList BuildRows(DataSnapshot data);

    // Özet isteyen raporlar bu metodu ezer.
    public virtual IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) => Array.Empty<ReportFact>();

    // Verilen durum adlarının her biri için kayıt sayısı.
    protected static List<ReportFact> CountFacts(
        IEnumerable<string> values, IReadOnlyDictionary<string, string> names)
    {
        Dictionary<string, int> counts = Statistics.CountByStatus(values, names);
        return names.Values.Select(name => new ReportFact(name, $"{counts.GetValueOrDefault(name)}")).ToList();
    }

    public override string ToString() => Title;

    public static List<Report> All() => new()
    {
        new DroneInventoryReport(), new MissionStatusReport(), new FlightHistoryReport(),
        new FlightDurationReport(), new FlightLogReport()
    };
}

public sealed class DroneInventoryReport : Report
{
    public override string Title => "İHA Envanter Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Drones;
    public override IList BuildRows(DataSnapshot data) => data.Drones.Select(DroneRow.From).ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) =>
        CountFacts(data.Drones.Select(d => d.Status), DisplayText.DroneStatuses);
}

public sealed class MissionStatusReport : Report
{
    public override string Title => "Görev Durum Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Missions;
    public override IList BuildRows(DataSnapshot data) =>
        data.Missions.Select(MissionRow.From).OrderBy(r => r.Status).ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) =>
        CountFacts(data.Missions.Select(m => m.Status), DisplayText.MissionStatuses);
}

public sealed class FlightHistoryReport : Report
{
    public override string Title => "Uçuş Geçmişi Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Flights;
    public override IList BuildRows(DataSnapshot data) =>
        data.Flights.OrderByDescending(f => f.TakeoffTime).Select(FlightRow.From).ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) => new List<ReportFact>
    {
        new("Tamamlanan uçuş", $"{data.Flights.Count(f => f.LandingTime.HasValue)}"),
        new("İniş bekleyen", $"{data.Flights.Count(f => !f.LandingTime.HasValue)}"),
        new("Toplam uçuş süresi", DisplayText.Duration(Statistics.TotalFlightMinutes(data)))
    };
}

public sealed class FlightDurationReport : Report
{
    public override string Title => "Uçuş Süreleri Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Durations;
    public override IList BuildRows(DataSnapshot data) =>
        data.Flights.Where(f => f.LandingTime.HasValue)
            .GroupBy(f => f.Drone?.DisplayName ?? "-")
            .Select(g => new DurationRow(
                g.Key, g.Count(), Math.Round(g.Sum(f => f.DurationMinutes), 1),
                DisplayText.Duration(g.Sum(f => f.DurationMinutes))))
            .OrderByDescending(r => r.TotalMinutes)
            .ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) => new List<ReportFact>
    {
        new("Uçuş yapan İHA", $"{data.Flights.Where(f => f.LandingTime.HasValue).Select(f => f.DroneId).Distinct().Count()}"),
        new("Toplam uçuş süresi", DisplayText.Duration(Statistics.TotalFlightMinutes(data)))
    };
}

public sealed class FlightLogReport : Report
{
    public override string Title => "Uçuş Günlükleri Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Logs;
    public override IList BuildRows(DataSnapshot data) =>
        data.Logs.OrderByDescending(l => l.RecordedAt).Select(LogRow.From).ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) =>
        CountFacts(data.Logs.Select(l => l.EventType), DisplayText.EventTypes);
}
