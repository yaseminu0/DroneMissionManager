using DroneMissionManager.Data;
using DroneMissionManager.Models;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class MissionRepository : RepositoryBase<Mission>
    {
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
    }
}
