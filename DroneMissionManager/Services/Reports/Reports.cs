using System.Collections;
using DroneMissionManager.Common;

namespace DroneMissionManager.Services.Reports;

// Her rapor aynı soyut sınıftan türer (kalıtım ve çok biçimlilik).
public abstract class Report
{
    public abstract string Title { get; }
    public abstract IReadOnlyList<ColumnSpec> ColumnSpecs { get; }
    public abstract IList BuildRows(DataSnapshot data);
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
}

public sealed class MissionStatusReport : Report
{
    public override string Title => "Görev Durum Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Missions;
    public override IList BuildRows(DataSnapshot data) =>
        data.Missions.Select(MissionRow.From).OrderBy(r => r.Status).ToList();
}

public sealed class FlightHistoryReport : Report
{
    public override string Title => "Uçuş Geçmişi Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Flights;
    public override IList BuildRows(DataSnapshot data) =>
        data.Flights.OrderByDescending(f => f.TakeoffTime).Select(FlightRow.From).ToList();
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
}

public sealed class FlightLogReport : Report
{
    public override string Title => "Uçuş Günlükleri Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Logs;
    public override IList BuildRows(DataSnapshot data) =>
        data.Logs.OrderByDescending(l => l.RecordedAt).Select(LogRow.From).ToList();
}
