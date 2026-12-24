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

    public static List<Report> All()
    {
        List<Report> reports = new()
        {
            new DroneInventoryReport(), new FleetReadinessReport(), new MissionStatusReport(), new FlightHistoryReport(),
            new FlightDurationReport(), new PilotReport(), new FlightLogReport()
        };
        if (Security.UserSession.CanView(Security.AppArea.Maintenance))
            reports.Add(new MaintenanceReport());
        if (Security.UserSession.CanView(Security.AppArea.Audit))
            reports.Add(new UserActivityReport());
        return reports;
    }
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

// Her İHA'nın uçuşa uygunluğu, toplam uçuş saati ve bir sonraki bakım eşiği.
public sealed record ReadinessRow(int Id, string Drone, string Status, string Readiness, string Reason, double Hours, string NextDue, double Battery) : IRow;

public sealed class FleetReadinessReport : Report
{
    public override string Title => "Filo Hazırlık Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => new ColumnSpec[]
    {
        new(nameof(ReadinessRow.Drone), "İHA"), new(nameof(ReadinessRow.Status), "Durum"),
        new(nameof(ReadinessRow.Readiness), "Uçuşa Uygun"), new(nameof(ReadinessRow.Reason), "Gerekçe / Uyarı"),
        new(nameof(ReadinessRow.Hours), "Uçuş Saati"), new(nameof(ReadinessRow.NextDue), "Sonraki Bakım"),
        new(nameof(ReadinessRow.Battery), "Batarya (%)")
    };

    public override IList BuildRows(DataSnapshot data) => data.Drones.Select(d =>
    {
        Readiness r = data.ReadinessOf(d);
        (DateTime? date, double? hours) = FleetRules.NextDue(d.Id, data.Maintenance);
        string next = string.Join(" / ", new[] { date?.ToString("dd.MM.yyyy"), hours is double h ? $"{h:0.#} sa" : null }.Where(s => s != null));
        return new ReadinessRow(d.Id, d.DisplayName, DisplayText.Translate(DisplayText.DroneStatuses, d.Status),
            r.CanFly ? "Evet" : "Hayır", r.CanFly ? string.Join(" ", r.Warnings) : r.Reason,
            Math.Round(data.FlightHours(d.Id), 1), next.Length > 0 ? next : "Belirlenmedi", d.BatteryLevel);
    }).OrderBy(r => r.Readiness).ThenBy(r => r.Drone).ToList();

    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) => new List<ReportFact>
    {
        new("Uçuşa uygun", $"{data.Drones.Count(d => data.ReadinessOf(d).CanFly)}"),
        new("Uçamaz", $"{data.Drones.Count(d => !data.ReadinessOf(d).CanFly)}"),
        new("Toplam uçuş saati", DisplayText.Duration(Statistics.TotalFlightMinutes(data)))
    };
}

public sealed class PilotReport : Report
{
    public override string Title => "Pilot Faaliyet Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Pilots;

    // Pilot adları uçuş/görev kayıtlarındaki bağlantıdan gelir; kullanıcı yönetimi yetkisi gerekmez.
    public override IList BuildRows(DataSnapshot data)
    {
        IEnumerable<CrewMember> pilots = data.Flights.Select(f => f.Pilot).Concat(data.Missions.Select(m => m.Pilot))
            .OfType<Models.User>().GroupBy(u => u.Id).Select(g => g.First())
            .Select(u => new CrewMember(u.Id, u.FullName, u.Username, u.Role, u.IsActive));
        return CrewService.Statistics(pilots, data);
    }

    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) => new List<ReportFact>
    {
        new("Pilotlu uçuş", $"{data.Flights.Count(f => f.PilotId != null)}"),
        new("Pilotu girilmemiş eski uçuş", $"{data.Flights.Count(f => f.PilotId == null)}"),
        new("Pilot sayısı", $"{data.Flights.Select(f => f.PilotId).Concat(data.Missions.Select(m => m.PilotId)).OfType<int>().Distinct().Count()}")
    };
}

public sealed class MaintenanceReport : Report
{
    public override string Title => "Bakım Geçmişi Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => Columns.Maintenance;
    public override IList BuildRows(DataSnapshot data) =>
        data.Maintenance.OrderByDescending(r => r.OpenedAt).Select(MaintenanceRow.From).ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data) =>
        CountFacts(data.Maintenance.Select(r => r.Status), DisplayText.MaintenanceStatuses);
}

// Denetim kaydından kullanıcı faaliyetleri (yalnızca yönetici).
public sealed class UserActivityReport : Report
{
    public override string Title => "Kullanıcı Faaliyet Raporu";
    public override IReadOnlyList<ColumnSpec> ColumnSpecs => new ColumnSpec[]
    {
        new(nameof(AuditRow.At), "Zaman", true), new(nameof(AuditRow.User), "Kullanıcı"),
        new(nameof(AuditRow.Action), "İşlem"), new(nameof(AuditRow.Entity), "Alan"),
        new(nameof(AuditRow.Summary), "Açıklama"), new(nameof(AuditRow.Result), "Sonuç")
    };
    public override IList BuildRows(DataSnapshot data) => AuditService.Recent(2000).Select(AuditText.Row).ToList();
    public override IReadOnlyList<ReportFact> BuildFacts(DataSnapshot data)
    {
        List<Models.AuditEntry> items = AuditService.Recent(2000);
        return new List<ReportFact>
        {
            new("Kayıt", $"{items.Count}"),
            new("Başarısız / reddedilen", $"{items.Count(a => !a.Succeeded)}"),
            new("Kullanıcı", $"{items.Select(a => a.Username).Distinct().Count()}")
        };
    }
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
