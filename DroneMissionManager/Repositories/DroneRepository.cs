using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class DroneRepository : RepositoryBase<Drone>
    {
        protected override AppArea Area => AppArea.Drones;

        protected override IQueryable<Drone> Query(AppDbContext db) => db.Drones.OrderBy(d => d.Id);

        protected override void CopyValues(Drone source, Drone target)
        {
            target.Model = source.Model;
            target.SerialNumber = source.SerialNumber;
            target.BatteryLevel = source.BatteryLevel;
            target.Status = source.Status;
        }

        // Durum, görev/uçuş/bakım kayıtlarıyla tutarlı olmalıdır.
        protected override void EnsureCanSave(AppDbContext db, Drone drone, Drone? previous)
        {
            if (previous?.Status == drone.Status)
                return;

            bool running = drone.Id != 0 && db.Missions.Any(m => m.DroneId == drone.Id && m.Status == MissionWorkflow.InProgress);
            bool inAir = drone.Id != 0 && db.Flights.Any(f => f.DroneId == drone.Id && f.LandingTime == null);

            if (drone.Status == "In Mission" && !running)
                throw new BusinessRuleException("\"Görevde\" durumu elle seçilemez; İHA'nın devam eden görevi olunca kendiliğinden atanır.");
            if (FleetRules.IsGroundedStatus(drone.Status) && (running || inAir))
                throw new BusinessRuleException(inAir
                    ? "İHA şu an havada (inişi girilmemiş uçuş var). Önce inişi kaydedin."
                    : "İHA'nın devam eden görevi var. Bakıma almadan önce görevi tamamlayın veya iptal edin.");

            // Bakımdan hizmete dönüş: açık bakım kaydı kapanmadan İHA uçuşa elverişli sayılmaz.
            if (previous != null && FleetRules.IsGroundedStatus(previous.Status) && !FleetRules.IsGroundedStatus(drone.Status))
            {
                MaintenanceRecord? open = db.MaintenanceRecords.AsNoTracking()
                    .FirstOrDefault(r => r.DroneId == drone.Id && r.Status != "Completed");
                if (open != null)
                    throw new BusinessRuleException($"Açık bakım kaydı var (Bakım #{open.Id}). Kaydı uçuşa elverişlilik onayıyla kapatmadan İHA hizmete alınamaz.");
            }
        }

        protected override void EnsureCanDelete(AppDbContext db, Drone drone)
        {
            int missions = db.Missions.Count(m => m.DroneId == drone.Id);
            int flights = db.Flights.Count(f => f.DroneId == drone.Id);
            int maintenance = db.MaintenanceRecords.Count(r => r.DroneId == drone.Id);
            if (missions > 0 || flights > 0 || maintenance > 0)
                throw new BusinessRuleException(
                    $"Bu İHA silinemez: bağlı {missions} görev, {flights} uçuş ve {maintenance} bakım kaydı var.");
        }

        protected override string Describe(Drone drone, Drone? previous = null) =>
            previous != null && previous.Status != drone.Status
                ? $"{drone.DisplayName}: {DisplayText.Translate(DisplayText.DroneStatuses, previous.Status)} → {DisplayText.Translate(DisplayText.DroneStatuses, drone.Status)}"
                : drone.DisplayName;
    }
}
