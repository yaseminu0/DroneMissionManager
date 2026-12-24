using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories;

// Kayıt katmanındaki ortak operasyon denetimleri (aynı veritabanı işlemi içinde çalışır).
internal static class OperationsGuard
{
    public static Drone RequireDrone(AppDbContext db, int droneId) =>
        db.Drones.AsNoTracking().FirstOrDefault(d => d.Id == droneId)
        ?? throw new BusinessRuleException("Seçilen İHA bulunamadı. Listeyi yenileyin.");

    public static Readiness ReadinessOf(AppDbContext db, Drone drone)
    {
        List<MaintenanceRecord> records = db.MaintenanceRecords.AsNoTracking().Where(r => r.DroneId == drone.Id).ToList();
        double hours = db.Flights.Where(f => f.DroneId == drone.Id && f.LandingTime != null).Sum(f => (double?)f.DurationMinutes) / 60.0 ?? 0;
        return FleetRules.Evaluate(drone, records, hours, DateTime.Now);
    }

    public static void RequireReady(AppDbContext db, Drone drone, string purpose)
    {
        Readiness readiness = ReadinessOf(db, drone);
        if (!readiness.CanFly)
            throw new BusinessRuleException($"{drone.DisplayName} {purpose}: {readiness.Reason}");
    }

    public static User RequirePilot(AppDbContext db, int pilotId)
    {
        User pilot = db.Users.AsNoTracking().FirstOrDefault(u => u.Id == pilotId)
            ?? throw new BusinessRuleException("Seçilen pilot bulunamadı.");
        if (!pilot.CanPilot)
            throw new BusinessRuleException($"{pilot.FullName} pilot olarak atanamaz (hesap etkin bir operatör veya yönetici olmalı).");
        return pilot;
    }

    // Görev bittiğinde/iptal edildiğinde ya da İHA değiştirildiğinde: İHA'nın başka süren
    // görevi yoksa "Görevde" durumundan "Müsait"e döner. Bakımdaki İHA'ya dokunulmaz.
    public static void ReleaseDrone(AppDbContext db, int droneId, int exceptMissionId)
    {
        bool stillBusy = db.Missions.Any(m => m.DroneId == droneId && m.Id != exceptMissionId && m.Status == MissionWorkflow.InProgress);
        Drone? drone = db.Drones.Find(droneId);
        if (!stillBusy && drone is { Status: "In Mission" })
            drone.Status = "Available";
    }

    public static void MarkInMission(AppDbContext db, int droneId)
    {
        Drone? drone = db.Drones.Find(droneId);
        if (drone != null && drone.Status is "Available" or "Maintenance Planned")
            drone.Status = "In Mission";
    }
}
