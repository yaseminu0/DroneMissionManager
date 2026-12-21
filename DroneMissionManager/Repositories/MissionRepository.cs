using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class MissionRepository : RepositoryBase<Mission>
    {
        protected override AppArea Area => AppArea.Missions;

        protected override IQueryable<Mission> Query(AppDbContext db) =>
            db.Missions.Include(m => m.Drone).OrderBy(m => m.Id);

        protected override void CopyValues(Mission source, Mission target)
        {
            target.Name = source.Name;
            target.Description = source.Description;
            target.Location = source.Location;
            target.PlannedStartDate = source.PlannedStartDate;
            target.PlannedEndDate = source.PlannedEndDate;
            target.Status = source.Status;
            target.DroneId = source.DroneId;
        }

        // Bir İHA aynı anda iki açık görevde olamaz.
        protected override void EnsureCanSave(AppDbContext db, Mission mission)
        {
            if (mission.DroneId == null || !mission.IsOpen)
                return;

            Mission? conflict = mission.FindConflict(
                db.Missions.AsNoTracking().Where(m => m.DroneId == mission.DroneId).ToList());
            if (conflict != null)
                throw new BusinessRuleException(conflict.ConflictMessage);
        }
    }
}
