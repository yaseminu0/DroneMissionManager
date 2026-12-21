using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services.Assistant;

// Sayısal sorular yapay zekâya bırakılmaz; doğrudan kayıtlardan hesaplanır.
public interface IQuestionAnswerer
{
    bool CanAnswer(Question question);
    string Answer(Question question, DataSnapshot data);
}

public sealed class DroneCountAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("iha", "drone") && q.AsksCount &&
        q.UsesOnly("iha", "drone", "musait", "bakim", "gorevde", "aktif");

    public string Answer(Question q, DataSnapshot data)
    {
        if (q.Has("bakim")) return $"Bakımda olan İHA sayısı: {data.Drones.Count(d => d.IsInMaintenance)}.";
        if (q.Has("musait")) return $"Müsait İHA sayısı: {Count(data, "Available")}.";
        if (q.Has("gorevde")) return $"Görevde olan İHA sayısı: {Count(data, "In Mission")}.";
        if (q.Has("aktif")) return $"Aktif (bakımda olmayan) İHA sayısı: {Statistics.ActiveDrones(data)}.";
        return $"Sistemde {data.Drones.Count} İHA kayıtlı.";
    }

    private static int Count(DataSnapshot data, string status) => data.Drones.Count(d => d.Status == status);
}

// "Kaç görev tamamlanmadı?", "Tamamlanmayan görevler hangileri?"
public sealed class IncompleteMissionAnswerer : IQuestionAnswerer
{
    private static readonly string[] Verbs = { "tamamlan", "bitm", "bitiril" };

    public bool CanAnswer(Question q) =>
        q.Has("gorev") && q.IsNegated && q.Has(Verbs) && q.HasOnly("gorev", "tamamlan", "bitm", "bitiril", "henuz", "hala");

    public string Answer(Question q, DataSnapshot data)
    {
        List<Mission> found = data.Missions.Where(m => m.Status != "Completed").ToList();
        if (found.Count == 0)
            return data.Missions.Count == 0 ? "Sistemde kayıtlı görev bulunmuyor." : "Bütün görevler tamamlandı.";

        var groups = Statistics.CountByStatus(found.Select(m => m.Status), DisplayText.MissionStatuses);
        return $"Tamamlanmayan görev sayısı: {found.Count}\r\n" +
               string.Join("\r\n", groups.Select(g => $"- {g.Key}: {g.Value}")) + "\r\n\r\nGörevler:\r\n" +
               string.Join("\r\n", found.Take(10).Select(m =>
                   $"- {m.Name} ({m.Location}): {DisplayText.Translate(DisplayText.MissionStatuses, m.Status)}"));
    }
}

public sealed class MissionByStatusAnswerer : IQuestionAnswerer
{
    private static readonly (string Stem, string Status)[] Map =
    {
        ("tamamlan", "Completed"), ("bekle", "Planned"), ("planlan", "Planned"),
        ("devam", "In Progress"), ("iptal", "Cancelled")
    };

    public bool CanAnswer(Question q) =>
        q.Has("gorev") && Map.Count(m => q.Has(m.Stem)) == 1 &&
        q.UsesOnly("gorev", "tamamlan", "bekle", "planlan", "devam", "eden", "edil", "iptal");

    public string Answer(Question q, DataSnapshot data)
    {
        string status = Map.First(m => q.Has(m.Stem)).Status;
        string name = DisplayText.MissionStatuses[status];
        List<Mission> found = data.Missions.Where(m => m.Status == status).ToList();

        if (found.Count == 0)
            return $"\"{name}\" durumunda görev bulunmuyor.";

        return $"\"{name}\" durumundaki görev sayısı: {found.Count}\r\n" +
               string.Join("\r\n", found.Take(10).Select(m => $"- {m.Name} ({m.Location})"));
    }
}

public sealed class MissionSummaryAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("gorev") && (q.AsksCount || q.Has("durum")) && q.UsesOnly("gorev", "durum", "dagilim");

    public string Answer(Question q, DataSnapshot data)
    {
        string total = $"Sistemde {data.Missions.Count} görev kayıtlı.";

        if (!q.Has("durum") || data.Missions.Count == 0)
            return total;

        var groups = Statistics.CountByStatus(data.Missions.Select(m => m.Status), DisplayText.MissionStatuses);
        return total + "\r\n" + string.Join("\r\n", groups.Select(g => $"- {g.Key}: {g.Value}"));
    }
}

public sealed class LatestMissionAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("gorev") && q.Words.Contains("son") && q.UsesOnly("gorev", "en", "son", "eklenen");

    public string Answer(Question q, DataSnapshot data)
    {
        Mission? m = data.Missions.MaxBy(x => x.Id);
        return m == null
            ? "Sistemde kayıtlı görev bulunmuyor."
            : $"En son eklenen görev: {m.Name}\r\nKonum: {m.Location}\r\n" +
              $"Durum: {DisplayText.Translate(DisplayText.MissionStatuses, m.Status)}\r\n" +
              $"Başlangıç: {m.PlannedStartDate:dd.MM.yyyy HH:mm}";
    }
}

public sealed class FlightDurationAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("ucus") && q.Has("sure") && q.Has("toplam") && q.UsesOnly("ucus", "sure");

    public string Answer(Question q, DataSnapshot data)
    {
        int open = data.Flights.Count(f => !f.LandingTime.HasValue);
        string text = $"Toplam uçuş süresi: {DisplayText.Duration(Statistics.TotalFlightMinutes(data))} " +
                      $"({data.Flights.Count - open} tamamlanmış uçuş).";
        return open == 0 ? text : $"{text}\r\nİniş kaydı olmayan {open} uçuş hesaba katılmadı.";
    }
}

public sealed class RecentFlightsAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("ucus") && q.Words.Contains("son") && q.UsesOnly("ucus", "en", "son");

    public string Answer(Question q, DataSnapshot data)
    {
        if (data.Flights.Count == 0)
            return "Sistemde uçuş kaydı bulunmuyor.";

        var rows = data.Flights.OrderByDescending(f => f.TakeoffTime).Take(5).Select(FlightRow.From);
        return "Son uçuş kayıtları:\r\n" + string.Join("\r\n", rows.Select(r =>
            $"- #{r.Id} {r.Drone} | {r.Takeoff:dd.MM.yyyy HH:mm} | " +
            (r.Landing == null ? "iniş kaydı yok" : $"{r.Minutes} dk")));
    }
}

public sealed class FlightCountAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) => q.Has("ucus") && q.AsksCount && q.UsesOnly("ucus");

    public string Answer(Question q, DataSnapshot data) => $"Sistemde {data.Flights.Count} uçuş kayıtlı.";
}

public sealed class WarningLogAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("uyari", "hata") && q.UsesOnly("uyari", "hata", "ucus", "gunlu", "log", "ve", "veya", "bulun");

    public string Answer(Question q, DataSnapshot data)
    {
        bool warnings = q.Has("uyari"), errors = q.Has("hata");
        List<FlightLog> found = data.Logs
            .Where(l => (warnings && l.EventType == "Warning") || (errors && l.EventType == "Error"))
            .OrderByDescending(l => l.RecordedAt)
            .ToList();

        if (found.Count == 0)
            return "Bu türde günlük kaydı bulunmuyor.";

        return $"Bulunan kayıt sayısı: {found.Count}\r\n" + string.Join("\r\n", found.Take(10).Select(l =>
            $"- {l.RecordedAt.ToLocalTime():dd.MM.yyyy HH:mm} | Uçuş #{l.FlightId} | " +
            $"{DisplayText.Translate(DisplayText.EventTypes, l.EventType)}: {l.Message}"));
    }
}

public sealed class LogCountAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        q.Has("gunlu", "log") && q.AsksCount && q.UsesOnly("gunlu", "log", "ucus");

    public string Answer(Question q, DataSnapshot data) => $"Sistemde {data.Logs.Count} uçuş günlüğü kayıtlı.";
}
