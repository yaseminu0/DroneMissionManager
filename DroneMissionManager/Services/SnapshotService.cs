using DroneMissionManager.Repositories;

namespace DroneMissionManager.Services;

public sealed class SnapshotService
{
    public DataSnapshot Load() => new(
        new DroneRepository().GetAll(),
        new MissionRepository().GetAll(),
        new FlightRepository().GetAll(),
        new FlightLogRepository().GetAll());
}
