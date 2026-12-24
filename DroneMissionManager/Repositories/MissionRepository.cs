using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class MissionRepository : RepositoryBase<Mission>
    {
        protected override AppArea Area => AppArea.Missions;

        protected override IQueryable<Mission> Query(AppDbContext db) =>
            db.Missions.Include(m => m.Drone).Include(m => m.Pilot).OrderBy(m => m.Id);

        protected override Mission Prepare(Mission mission)
        {
            if (mission.Pilot != null)
                mission.Pilot.PasswordHash = "";
            return mission;
        }

        protected override void CopyValues(Mission source, Mission target)
        {
            target.Name = source.Name;
            target.Description = source.Description;
            target.Location = source.Location;
            target.PlannedStartDate = source.PlannedStartDate;
            target.PlannedEndDate = source.PlannedEndDate;
            target.Status = source.Status;
            target.DroneId = source.DroneId;
            target.MissionType = source.MissionType;
            target.Latitude = source.Latitude;
            target.Longitude = source.Longitude;
            target.PilotId = source.PilotId;
        }

        // Yaşam döngüsü, İHA uygunluğu, pilot ve çakışma kuralları.
        protected override void EnsureCanSave(AppDbContext db, Mission mission, Mission? previous)
        {
            if (previous != null && MissionWorkflow.IsTerminal(previous.Status))
                throw new BusinessRuleException("Tamamlanan veya iptal edilen görev değiştirilemez.");
            if (!MissionWorkflow.CanMove(previous?.Status, mission.Status))
                throw new BusinessRuleException(MissionWorkflow.Explain(previous?.Status, mission.Status));

            bool needsCrew = mission.Status is MissionWorkflow.Approved or MissionWorkflow.InProgress;
            if (needsCrew && mission.DroneId == null)
                throw new BusinessRuleException("Onaylanan veya başlayan göreve bir İHA atanmalıdır.");
            if (needsCrew && mission.PilotId == null)
                throw new BusinessRuleException("Onaylanan veya başlayan göreve bir pilot atanmalıdır.");

            if (mission.PilotId is int pilotId && (previous?.PilotId != pilotId || needsCrew))
                OperationsGuard.RequirePilot(db, pilotId);

            // Onaylanan/başlayan göreve atanan İHA uçuşa elverişli olmalıdır (planlı görevde
            // yalnızca uyarı gösterilir: bakım görev zamanına kadar bitebilir). Aynı İHA ile süren
            // görevi olduğu gibi kaydetmek (ör. açıklama düzeltmek) engellenmez.
            if (mission.DroneId is int droneId && needsCrew)
            {
                Drone drone = OperationsGuard.RequireDrone(db, droneId);
                bool unchangedRunning = previous is { Status: MissionWorkflow.InProgress } && previous.DroneId == droneId;
                if (!unchangedRunning)
                    OperationsGuard.RequireReady(db, drone, "göreve atanamaz");
            }

            if (mission.Status == MissionWorkflow.Completed &&
                db.Flights.Any(f => f.MissionId == mission.Id && f.LandingTime == null))
                throw new BusinessRuleException("Görevin havada olan uçuşu var. Önce uçuşun inişini kaydedin.");

            if (mission.DroneId != null && mission.IsOpen)
            {
                Mission? conflict = mission.FindConflict(
                    db.Missions.AsNoTracking().Where(m => m.DroneId == mission.DroneId).ToList());
                if (conflict != null)
                    throw new BusinessRuleException(conflict.ConflictMessage);
            }

            if (mission.PilotId != null && mission.IsOpen)
            {
                Mission? busy = db.Missions.AsNoTracking()
                    .Where(m => m.PilotId == mission.PilotId && m.Id != mission.Id &&
                                (m.Status == MissionWorkflow.Planned || m.Status == MissionWorkflow.Approved || m.Status == MissionWorkflow.InProgress))
                    .AsEnumerable()
                    .FirstOrDefault(m => m.PlannedStartDate < mission.PlannedEndDate && mission.PlannedStartDate < m.PlannedEndDate);
                if (busy != null)
                    throw new BusinessRuleException($"Pilot bu saatlerde başka görevde: {busy.Name} ({busy.PlannedStartDate:dd.MM HH:mm} - {busy.PlannedEndDate:dd.MM HH:mm}).");
            }
        }

        // İHA durumu görevle eşlenir: görev başlayınca "Görevde", bitince/iptalde "Müsait".
        protected override void AfterSave(AppDbContext db, Mission mission, Mission? previous)
        {
            if (previous is { Status: MissionWorkflow.InProgress, DroneId: int oldDrone } &&
                (mission.Status != MissionWorkflow.InProgress || mission.DroneId != oldDrone))
                OperationsGuard.ReleaseDrone(db, oldDrone, mission.Id);
            if (mission.Status == MissionWorkflow.InProgress && mission.DroneId is int droneId)
                OperationsGuard.MarkInMission(db, droneId);
            db.SaveChanges();
        }

        protected override void EnsureCanDelete(AppDbContext db, Mission mission)
        {
            int flights = db.Flights.Count(f => f.MissionId == mission.Id);
            if (flights > 0)
                throw new BusinessRuleException($"Bu görev silinemez: bağlı {flights} uçuş kaydı var. Görevi iptal edebilirsiniz.");
            if (mission.Status == MissionWorkflow.InProgress)
                throw new BusinessRuleException("Devam eden görev silinemez. Önce tamamlayın veya iptal edin.");
        }

        protected override string Describe(Mission mission, Mission? previous = null) =>
            previous != null && previous.Status != mission.Status
                ? $"{mission.Name}: {DisplayText.Translate(DisplayText.MissionStatuses, previous.Status)} → {DisplayText.Translate(DisplayText.MissionStatuses, mission.Status)}"
                : mission.Name;
    }
}
