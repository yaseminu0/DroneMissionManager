using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class FlightRepository : RepositoryBase<Flight>
    {
        protected override AppArea Area => AppArea.Flights;

        protected override IQueryable<Flight> Query(AppDbContext db) =>
            db.Flights.Include(f => f.Drone).Include(f => f.Mission).Include(f => f.Pilot).OrderBy(f => f.Id);

        protected override Flight Prepare(Flight flight)
        {
            if (flight.Pilot != null)
                flight.Pilot.PasswordHash = "";
            return flight;
        }

        protected override void CopyValues(Flight source, Flight target)
        {
            target.TakeoffTime = source.TakeoffTime;
            target.LandingTime = source.LandingTime;
            target.DurationMinutes = source.DurationMinutes;
            target.Notes = source.Notes;
            target.DroneId = source.DroneId;
            target.MissionId = source.MissionId;
            target.PilotId = source.PilotId;
            // Kontrol listesi kayıt anında bir kez onaylanır; sonradan değiştirilmez.
        }

        public int CountLogs(int flightId)
        {
            UserSession.DemandView(Area);
            using var db = new AppDbContext();
            return db.FlightLogs.Count(log => log.FlightId == flightId);
        }

        protected override void BeforeSave(AppDbContext db, Flight flight, Flight? previous)
        {
            flight.CalculateDuration();     // süre arayüzden değil, buradan gelir
            if (previous == null)
            {
                flight.PreflightCompletedAt = DateTime.UtcNow;
                flight.PreflightById = UserSession.Current?.Id;
                flight.PreflightChecks = PreflightChecklist.Join(PreflightChecklist.Parse(flight.PreflightChecks));
            }
        }

        // Uçuş kuralları: zaman, İHA uygunluğu, görev/İHA eşleşmesi, pilot ve çakışmalar.
        protected override void EnsureCanSave(AppDbContext db, Flight flight, Flight? previous)
        {
            DateTime now = DateTime.UtcNow;
            if (flight.TakeoffTime > now + OperationsClock.FutureTolerance)
                throw new BusinessRuleException("Kalkış zamanı gelecekte olamaz. Planlanan uçuşlar görev olarak kaydedilir.");
            if (flight.LandingTime > now + OperationsClock.FutureTolerance)
                throw new BusinessRuleException("İniş zamanı gelecekte olamaz.");

            bool isNew = previous == null;
            Drone drone = OperationsGuard.RequireDrone(db, flight.DroneId);
            bool droneChanged = isNew || previous!.DroneId != flight.DroneId;
            if (droneChanged)
                OperationsGuard.RequireReady(db, drone, "ile uçuş kaydedilemez");

            if (isNew)
            {
                if (flight.PilotId == null)
                    throw new BusinessRuleException("Uçuşu yapan pilotu seçin.");
                IReadOnlyList<PreflightChecklist.Item> missing = PreflightChecklist.Missing(flight.PreflightChecks).ToList();
                if (missing.Count > 0)
                    throw new BusinessRuleException("Uçuş öncesi kontrol listesi tamamlanmadı: " +
                                                    string.Join("; ", missing.Select(item => item.Text)) + ".");
            }
            if (flight.PilotId is int pilotId && (isNew || previous!.PilotId != pilotId))
                OperationsGuard.RequirePilot(db, pilotId);

            if (flight.MissionId is int missionId)
            {
                Mission mission = db.Missions.AsNoTracking().FirstOrDefault(m => m.Id == missionId)
                    ?? throw new BusinessRuleException("Seçilen görev bulunamadı.");
                if (mission.DroneId == null)
                    throw new BusinessRuleException($"\"{mission.Name}\" görevine İHA atanmamış. Önce göreve İHA atayın.");
                if (mission.DroneId != flight.DroneId)
                    throw new BusinessRuleException($"Uçuşun İHA'sı, \"{mission.Name}\" görevine atanan İHA ile aynı olmalıdır.");
                bool missionChanged = isNew || previous!.MissionId != missionId;
                if (missionChanged && mission.Status is not (MissionWorkflow.Approved or MissionWorkflow.InProgress))
                    throw new BusinessRuleException($"Uçuş yalnızca onaylanmış veya devam eden göreve bağlanabilir (\"{mission.Name}\": " +
                                                    $"{DisplayText.Translate(DisplayText.MissionStatuses, mission.Status)}).");
                DateTime windowStart = OperationsClock.MissionToUtc(mission.PlannedStartDate) - OperationsClock.EarlyTakeoffTolerance;
                DateTime windowEnd = OperationsClock.MissionToUtc(mission.PlannedEndDate);
                if (missionChanged || previous!.TakeoffTime != flight.TakeoffTime)
                {
                    if (flight.TakeoffTime < windowStart || flight.TakeoffTime > windowEnd)
                        throw new BusinessRuleException(
                            $"Kalkış zamanı görev penceresinin dışında ({mission.PlannedStartDate:dd.MM HH:mm} - {mission.PlannedEndDate:dd.MM HH:mm}; " +
                            $"en çok {OperationsClock.EarlyTakeoffTolerance.TotalMinutes:0} dk erken kalkılabilir).");
                }
            }

            // Aynı İHA veya aynı pilot aynı anda iki uçuşta olamaz. İnişi girilmemiş uçuş
            // "şu an havada" kabul edilir.
            DateTime takeoff = flight.TakeoffTime;
            int? pilot = flight.PilotId;
            IQueryable<Flight> candidates = db.Flights.AsNoTracking()
                .Where(f => f.Id != flight.Id && (f.DroneId == flight.DroneId || (pilot != null && f.PilotId == pilot)))
                .Where(f => f.LandingTime == null || f.LandingTime > takeoff);
            if (flight.LandingTime is DateTime landing)
                candidates = candidates.Where(f => f.TakeoffTime < landing);
            List<Flight> overlapping = candidates.ToList();
            if (overlapping.FirstOrDefault(f => f.DroneId == flight.DroneId) is Flight sameDrone)
                throw new BusinessRuleException($"Bu İHA aynı saatlerde başka bir uçuşta: {sameDrone.FlightNumber} " +
                                                $"({sameDrone.TakeoffTime.ToLocalTime():dd.MM HH:mm} - {(sameDrone.LandingTime?.ToLocalTime().ToString("HH:mm") ?? "havada")}).");
            if (overlapping.FirstOrDefault() is Flight samePilot)
                throw new BusinessRuleException($"Pilot aynı saatlerde başka bir uçuşta: {samePilot.FlightNumber}.");
        }

        // Onaylı göreve ilk uçuş kaydedilince görev "Devam Ediyor" olur ve İHA "Görevde"ye geçer.
        protected override void AfterSave(AppDbContext db, Flight flight, Flight? previous)
        {
            if (flight.MissionId is int missionId && db.Missions.Find(missionId) is Mission { Status: MissionWorkflow.Approved } mission)
            {
                mission.Status = MissionWorkflow.InProgress;
                OperationsGuard.MarkInMission(db, flight.DroneId);
                AuditService.Add(db, "Update", nameof(Mission), mission.Id, $"{mission.Name}: ilk uçuşla Devam Ediyor durumuna geçti");
                db.SaveChanges();
            }
        }

        // Uçuş geçmişi korunur: günlük kaydı olan uçuş silinmez (önce günlükler bilinçli olarak silinmeli).
        protected override void EnsureCanDelete(AppDbContext db, Flight flight)
        {
            int logs = db.FlightLogs.Count(log => log.FlightId == flight.Id);
            if (logs > 0)
                throw new BusinessRuleException($"Bu uçuş silinemez: bağlı {logs} günlük kaydı var. Uçuş geçmişi korunur.");
        }

        protected override string Describe(Flight flight, Flight? previous = null) =>
            $"{Flight.FormatNumber(flight.Id)} · İHA #{flight.DroneId}" + (flight.LandingTime.HasValue ? $" · {flight.DurationMinutes:0} dk" : " · havada");
    }
}
