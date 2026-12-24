using DroneMissionManager.Repositories;
using DroneMissionManager.Security;

namespace DroneMissionManager.Services;

public sealed class SnapshotService
{
    public DataSnapshot Load() => new(
        new DroneRepository().GetAll(),
        new MissionRepository().GetAll(),
        new FlightRepository().GetAll(),
        new FlightLogRepository().GetAll())
    {
        Maintenance = UserSession.CanView(AppArea.Maintenance) ? new MaintenanceRepository().GetAll() : Array.Empty<Models.MaintenanceRecord>()
    };
}
