using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

// Veri okuma ile hesaplama birbirinden ayrılır.
public sealed record DataSnapshot(
    IReadOnlyList<Drone> Drones,
    IReadOnlyList<Mission> Missions,
    IReadOnlyList<Flight> Flights,
    IReadOnlyList<FlightLog> Logs);
