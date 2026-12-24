using System.Text;
using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services
{
    // Modele gönderilen metin: veritabanından önceden hesaplanmış özetler (bütün kayıtlar
    // üzerinden) ve son kayıt örnekleri. Serbest metinler temizlenir ve kısaltılır; veri bloğunu
    // kapatmaya çalışan işaretler silinir (istem enjeksiyonuna karşı).
    public class AssistantContextService
    {
        private const int Limit = 10;
        private const int FleetLimit = 150;

        public string BuildContext(DataSnapshot data)
        {
            StringBuilder text = new();
            DateTime now = DateTime.Now;
            text.AppendLine($"Rapor zamanı: {now:dd.MM.yyyy HH:mm}");
            text.AppendLine("HESAPLANMIŞ ÖZET (bütün kayıtlardan, kesin değerler):");
            text.AppendLine($"İHA: {data.Drones.Count}, aktif: {Statistics.ActiveDrones(data)}, " +
                            $"uçuşa uygun: {data.Drones.Count(d => data.ReadinessOf(d).CanFly)}, uçamaz: {data.Drones.Count(d => !data.ReadinessOf(d).CanFly)}");
            text.AppendLine($"Görev: {data.Missions.Count}, " + string.Join(", ", DisplayText.MissionStatuses.Select(s =>
                $"{s.Value}: {data.Missions.Count(m => m.Status == s.Key)}")));
            text.AppendLine("Görev türleri: " + string.Join(", ", data.Missions.GroupBy(m => DisplayText.Translate(DisplayText.MissionTypes, m.MissionType ?? ""))
                .Select(g => $"{g.Key}: {g.Count()}")));
            text.AppendLine($"Uçuş: {data.Flights.Count} (havada: {data.Flights.Count(f => f.IsInAir)}), toplam süre: " +
                DisplayText.Duration(Statistics.TotalFlightMinutes(data)));
            text.AppendLine($"Günlük: {data.Logs.Count}, uyarı: {data.Logs.Count(l => l.EventType == "Warning")}, " +
                $"hata: {data.Logs.Count(l => l.EventType == "Error")}, konumlu: {data.Logs.Count(l => l.HasPosition)}");
            text.AppendLine($"Bakım kaydı: {data.Maintenance.Count}, açık: {data.Maintenance.Count(r => r.IsOpen)}");

            text.AppendLine().AppendLine($"FİLO (İHA başına, en çok {FleetLimit}):");
            foreach (Drone drone in data.Drones.Take(FleetLimit))
            {
                Readiness readiness = data.ReadinessOf(drone);
                (DateTime? dueDate, double? dueHours) = FleetRules.NextDue(drone.Id, data.Maintenance);
                text.AppendLine(Clean(
                    $"{drone.DisplayName} | durum: {DisplayText.Translate(DisplayText.DroneStatuses, drone.Status)} | " +
                    $"uçuşa uygun: {(readiness.CanFly ? "evet" : "hayır - " + readiness.Reason)} | " +
                    $"uçuş saati: {data.FlightHours(drone.Id):0.0} | kayıtlı batarya: %{drone.BatteryLevel:0} | " +
                    $"sonraki bakım: {(dueDate?.ToString("dd.MM.yyyy") ?? "-")}{(dueHours is double h ? $" / {h:0.#} sa" : "")}" +
                    (readiness.Warnings.Count > 0 ? " | uyarı: " + string.Join(" ", readiness.Warnings) : ""), 400));
            }

            List<PilotRow> pilots = CrewService.Statistics(
                data.Flights.Select(f => f.Pilot).Concat(data.Missions.Select(m => m.Pilot)).OfType<User>()
                    .GroupBy(u => u.Id).Select(g => g.First()).Select(u => new CrewMember(u.Id, u.FullName, u.Username, u.Role, u.IsActive)), data);
            if (pilots.Count > 0)
            {
                text.AppendLine().AppendLine("PİLOTLAR (kayıtlardan):");
                foreach (PilotRow p in pilots.Take(50))
                    text.AppendLine(Clean($"{p.FullName} | uçuş: {p.Flights} | süre: {DisplayText.ShortDuration(p.Hours * 60)} | açık görev: {p.OpenMissions} | durum: {p.State}", 200));
            }

            Add(text, "SON GÖREVLER", data.Missions.OrderByDescending(m => m.Id).Take(Limit).Select(MissionRow.From), Columns.Missions, data.Missions.Count);
            Add(text, "SON UÇUŞLAR", data.Flights.OrderByDescending(f => f.TakeoffTime).Take(Limit).Select(FlightRow.From), Columns.Flights, data.Flights.Count);
            Add(text, "SON GÜNLÜKLER", data.Logs.OrderByDescending(l => l.RecordedAt).Take(Limit).Select(LogRow.From), Columns.Logs, data.Logs.Count);
            if (data.Maintenance.Count > 0)
                Add(text, "SON BAKIM KAYITLARI", data.Maintenance.OrderByDescending(r => r.OpenedAt).Take(Limit).Select(MaintenanceRow.From), Columns.Maintenance, data.Maintenance.Count);
            return text.ToString();
        }

        // Satırlar modele Türkçe sütun adlarıyla gönderilir.
        private static void Add<T>(StringBuilder text, string title, IEnumerable<T> rows, ColumnSpec[] columns, int total)
        {
            List<T> list = rows.ToList();
            text.AppendLine().AppendLine($"{title} ({list.Count}/{total}):");
            foreach (T row in list)
            {
                string line = string.Join(" | ", columns.Select(c =>
                    $"{c.Caption}: {typeof(T).GetProperty(c.Field)!.GetValue(row)}"));
                text.AppendLine(Clean(line, 300));
            }
        }

        // Serbest metni tek satıra indirir, denetim karakterlerini ve veri bloğu işaretlerini siler.
        public static string Clean(string value, int max)
        {
            StringBuilder result = new(Math.Min(value.Length, max));
            foreach (char c in value)
            {
                if (result.Length >= max)
                    break;
                result.Append(char.IsControl(c) ? ' ' : c);
            }
            string line = result.ToString().Replace("<<<", "«").Replace(">>>", "»").Replace("```", "'");
            return value.Length > max ? line + "…" : line;
        }
    }
}
