using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class FlightLogRepository : RepositoryBase<FlightLog>
    {
        protected override AppArea Area => AppArea.FlightLogs;

        protected override IQueryable<FlightLog> Query(AppDbContext db) =>
            db.FlightLogs
                .Include(log => log.Flight)
                    .ThenInclude(flight => flight!.Drone)
                .OrderByDescending(log => log.RecordedAt);

        protected override void CopyValues(FlightLog source, FlightLog target)
        {
            target.RecordedAt = source.RecordedAt;
            target.EventType = source.EventType;
            target.Message = source.Message;
            target.FlightId = source.FlightId;
        }
    }
}
