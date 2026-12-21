using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;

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

        protected override void EnsureCanDelete(AppDbContext db, Drone drone)
        {
            int missions = db.Missions.Count(m => m.DroneId == drone.Id);
            int flights = db.Flights.Count(f => f.DroneId == drone.Id);

            if (missions > 0 || flights > 0)
                throw new BusinessRuleException(
                    $"Bu İHA silinemez: bağlı {missions} görev ve {flights} uçuş kaydı var.");
        }
    }
}
