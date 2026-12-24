using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services.Assistant;

// "Hangi İHA'lar bakıma ihtiyaç duyuyor?", "bakımı gelen iha", "uçamayan iha'lar"
public sealed class MaintenanceNeedAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        !q.IsNegated && q.Has("bakim") && !q.AsksCount &&
        q.HasOnly("iha", "drone", "bakim", "ihtiyac", "gerek", "gelen", "yaklas", "gecmis", "gecen", "lazim", "duyan", "duyuyor", "hangi", "liste", "lar", "ler", "ya", "ye");

    public string Answer(Question q, DataSnapshot data)
    {
        List<string> lines = new();
        foreach (Drone drone in data.Drones)
        {
            Readiness r = data.ReadinessOf(drone);
            if (!r.CanFly)
                lines.Add($"• {drone.DisplayName}: {r.Reason}");
            else if (r.Warnings.Any(w => w.Contains("Bakım") || w.Contains("bakım")))
                lines.Add($"• {drone.DisplayName}: {string.Join(" ", r.Warnings.Where(w => w.Contains("akım")))}");
        }
        int open = data.Maintenance.Count(r => r.IsOpen);
        return lines.Count == 0
            ? $"Kayıtlara göre bakım gerektiren veya bakımı yaklaşan İHA yok. Açık bakım kaydı: {open}."
            : $"Bakım gerektiren / bakımı yaklaşan İHA'lar ({lines.Count}):\n" + string.Join("\n", lines) + $"\nAçık bakım kaydı: {open}.";
    }
}

// "Hangi İHA'lar uçuşa hazır?", "uçabilecek iha", "uygun drone"
public sealed class ReadinessAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        !q.IsNegated && q.Has("iha", "drone") && q.Has("hazir", "uygun", "ucabil", "ucusa") &&
        q.HasOnly("iha", "drone", "hazir", "uygun", "ucabil", "ucusa", "ucus", "gorev", "icin", "hangi", "kac", "sayi", "lar", "ler", "durum");

    public string Answer(Question q, DataSnapshot data)
    {
        List<Drone> ready = data.Drones.Where(d => data.ReadinessOf(d).CanFly).ToList();
        if (q.AsksCount)
            return $"Uçuşa uygun İHA sayısı: {ready.Count} / {data.Drones.Count}.";
        return ready.Count == 0
            ? "Kayıtlara göre şu anda uçuşa uygun İHA yok."
            : $"Uçuşa uygun İHA'lar ({ready.Count}):\n" + string.Join("\n", ready.Select(d =>
            {
                Readiness r = data.ReadinessOf(d);
                return $"• {d.DisplayName} · {data.FlightHours(d.Id):0.0} sa uçuş" + (r.Warnings.Count > 0 ? " · uyarı: " + string.Join(" ", r.Warnings) : "");
            }));
    }
}

// "Pilotların uçuş saatleri", "en çok uçan pilot"
public sealed class PilotHoursAnswerer : IQuestionAnswerer
{
    public bool CanAnswer(Question q) =>
        !q.IsNegated && q.Has("pilot") &&
        q.HasOnly("pilot", "ucus", "saat", "sure", "en", "cok", "fazla", "ucan", "ucmus", "istatistik", "hangi", "kac", "sayi", "lar", "ler", "in", "nin", "toplam");

    public string Answer(Question q, DataSnapshot data)
    {
        List<PilotRow> pilots = CrewService.Statistics(
            data.Flights.Select(f => f.Pilot).Concat(data.Missions.Select(m => m.Pilot)).OfType<User>()
                .GroupBy(u => u.Id).Select(g => g.First()).Select(u => new CrewMember(u.Id, u.FullName, u.Username, u.Role, u.IsActive)), data);
        int unknown = data.Flights.Count(f => f.PilotId == null);
        string note = unknown > 0 ? $"\n({unknown} eski uçuşta pilot kaydı yok.)" : "";
        if (pilots.Count == 0)
            return "Kayıtlarda pilotu girilmiş uçuş veya görev yok." + note;
        if (q.AsksCount)
            return $"Kayıtlarda {pilots.Count} pilot var." + note;
        return "Pilotların uçuş süreleri (kayıtlardan):\n" +
               string.Join("\n", pilots.Select(p => $"• {p.FullName}: {p.Flights} uçuş, {DisplayText.ShortDuration(p.Hours * 60)}")) + note;
    }
}
