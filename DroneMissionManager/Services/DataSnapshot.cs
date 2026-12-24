using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

// Veri okuma ile hesaplama birbirinden ayrılır.
public sealed record DataSnapshot(
    IReadOnlyList<Drone> Drones,
    IReadOnlyList<Mission> Missions,
    IReadOnlyList<Flight> Flights,
    IReadOnlyList<FlightLog> Logs)
{
    // Bakım kayıtları (görme yetkisi olmayan rolde boş).
    public IReadOnlyList<MaintenanceRecord> Maintenance { get; init; } = Array.Empty<MaintenanceRecord>();

    public Readiness ReadinessOf(Drone drone) =>
        FleetRules.Evaluate(drone, Maintenance, FleetRules.FlightHours(drone.Id, Flights), DateTime.Now);

    public double FlightHours(int droneId) => FleetRules.FlightHours(droneId, Flights);
}
