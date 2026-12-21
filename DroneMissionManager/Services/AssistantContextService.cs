using System.Text;
using DroneMissionManager.Common;

namespace DroneMissionManager.Services
{
    // Modele gönderilen metin: önceden hesaplanmış özet ve son kayıtlar.
    public class AssistantContextService
    {
        private const int Limit = 10;

        public string BuildContext(DataSnapshot data)
        {
            StringBuilder text = new();
            text.AppendLine("HESAPLANMIŞ ÖZET (kesin değerler):");
            text.AppendLine($"İHA: {data.Drones.Count}, aktif: {Statistics.ActiveDrones(data)}");
            text.AppendLine($"Görev: {data.Missions.Count}, " +
                $"tamamlanan: {Statistics.MissionsWithStatus(data, "Completed")}, " +
                $"tamamlanmayan: {Statistics.IncompleteMissions(data)} " +
                $"(bekleyen: {Statistics.MissionsWithStatus(data, "Planned")}, " +
                $"devam eden: {Statistics.MissionsWithStatus(data, "In Progress")}, " +
                $"iptal edilen: {Statistics.MissionsWithStatus(data, "Cancelled")})");
            text.AppendLine($"Uçuş: {data.Flights.Count}, toplam süre: " +
                DisplayText.Duration(Statistics.TotalFlightMinutes(data)));
            text.AppendLine($"Günlük: {data.Logs.Count}, uyarı: {data.Logs.Count(l => l.EventType == "Warning")}, " +
                $"hata: {data.Logs.Count(l => l.EventType == "Error")}");

            Add(text, "İHA KAYITLARI", data.Drones.Take(Limit).Select(DroneRow.From), Columns.Drones, data.Drones.Count);
            Add(text, "SON GÖREVLER", data.Missions.OrderByDescending(m => m.Id).Take(Limit)
                .Select(MissionRow.From), Columns.Missions, data.Missions.Count);
            Add(text, "SON UÇUŞLAR", data.Flights.OrderByDescending(f => f.TakeoffTime).Take(Limit)
                .Select(FlightRow.From), Columns.Flights, data.Flights.Count);
            Add(text, "SON GÜNLÜKLER", data.Logs.OrderByDescending(l => l.RecordedAt).Take(Limit)
                .Select(LogRow.From), Columns.Logs, data.Logs.Count);

            return text.ToString();
        }

        // Satırlar modele Türkçe sütun adlarıyla gönderilir.
        private static void Add<T>(
            StringBuilder text, string title, IEnumerable<T> rows, ColumnSpec[] columns, int total)
        {
            List<T> list = rows.ToList();
            text.AppendLine().AppendLine($"{title} ({list.Count}/{total}):");

            foreach (T row in list)
            {
                string line = string.Join(" | ", columns.Select(c =>
                    $"{c.Caption}: {typeof(T).GetProperty(c.Field)!.GetValue(row)}"));
                text.AppendLine(line.Length > 300 ? line[..300] : line);
            }
        }
    }
}
