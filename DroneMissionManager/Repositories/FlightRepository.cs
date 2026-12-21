using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class FlightRepository : RepositoryBase<Flight>
    {
        protected override AppArea Area => AppArea.Flights;

        protected override IQueryable<Flight> Query(AppDbContext db) =>
            db.Flights.Include(f => f.Drone).Include(f => f.Mission).OrderBy(f => f.Id);

        protected override void CopyValues(Flight source, Flight target)
        {
            target.TakeoffTime = source.TakeoffTime;
            target.LandingTime = source.LandingTime;
            target.DurationMinutes = source.DurationMinutes;
            target.Notes = source.Notes;
            target.DroneId = source.DroneId;
            target.MissionId = source.MissionId;
        }

        public int CountLogs(int flightId)
        {
            using var db = new AppDbContext();
            return db.FlightLogs.Count(log => log.FlightId == flightId);
        }
    }
}
