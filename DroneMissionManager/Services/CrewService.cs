using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Services;

// Ekip bilgisi için parola özeti içermeyen küçük kayıt (seçim listeleri ve raporlar için).
public sealed record CrewMember(int Id, string FullName, string Username, string Role, bool IsActive)
{
    public string Label => $"{FullName} · {DisplayText.Translate(DisplayText.Roles, Role)}" + (IsActive ? "" : " (devre dışı)");
}

// Pilot ve teknisyen listeleri Kullanıcılar tablosundan gelir (ayrı bir pilot tablosu yoktur):
// pilot = etkin operatör veya yönetici, teknisyen = etkin teknisyen veya yönetici.
// Kullanıcı yönetimi yetkisi gerekmez; yalnızca oturum ve ilgili operasyon alanını görme yetkisi.
public sealed class CrewService
{
    public List<CrewMember> Pilots(bool includeInactive = false) => Load(AppArea.Flights, u => u.Role == User.Operator || u.Role == User.Admin, includeInactive);

    public List<CrewMember> Technicians(bool includeInactive = false) => Load(AppArea.Maintenance, u => u.Role == User.Technician || u.Role == User.Admin, includeInactive);

    private static List<CrewMember> Load(AppArea area, System.Linq.Expressions.Expression<Func<User, bool>> role, bool includeInactive)
    {
        UserSession.DemandView(area);
        using AppDbContext db = new();
        return db.Users.AsNoTracking().Where(role).Where(u => includeInactive || u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new CrewMember(u.Id, u.FullName, u.Username, u.Role, u.IsActive))
            .ToList();
    }

    // Pilot başına uçuş sayısı, süre ve görevler (yalnızca kayıtlardan hesaplanır).
    public static List<PilotRow> Statistics(IEnumerable<CrewMember> pilots, DataSnapshot data) =>
        pilots.Select(p =>
        {
            List<Flight> flights = data.Flights.Where(f => f.PilotId == p.Id).ToList();
            List<Mission> missions = data.Missions.Where(m => m.PilotId == p.Id).ToList();
            return new PilotRow(p.Id, p.FullName, p.Username, DisplayText.Translate(DisplayText.Roles, p.Role),
                flights.Count, flights.Where(f => f.LandingTime.HasValue).Sum(f => f.DurationMinutes) / 60.0,
                missions.Count, missions.Count(m => m.IsOpen),
                flights.Count == 0 ? null : flights.Max(f => f.TakeoffTime).ToLocalTime(),
                !p.IsActive ? "Devre dışı" : flights.Any(f => f.IsInAir) ? "Uçuşta" : missions.Any(m => m.Status == "In Progress") ? "Görevde" : "Müsait");
        }).OrderByDescending(r => r.Hours).ToList();
}
