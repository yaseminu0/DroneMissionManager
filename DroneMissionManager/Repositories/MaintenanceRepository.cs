using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories;

// Bakım kayıtları ve İHA durumuyla eşleşmesi:
//   Açık / Çalışılıyor → İHA "Bakımda", Test Ediliyor → "Test Aşamasında",
//   Tamamlandı (yapılan iş + elverişlilik onayı) → "Bakımı Tamamlandı" (hizmete alınmayı bekler).
// İHA kendiliğinden "Müsait" olmaz; yetkili kişi Bakım Panosu'ndan hizmete alır.
public class MaintenanceRepository : RepositoryBase<MaintenanceRecord>
{
    protected override AppArea Area => AppArea.Maintenance;

    protected override IQueryable<MaintenanceRecord> Query(AppDbContext db) =>
        db.MaintenanceRecords.Include(r => r.Drone).Include(r => r.Technician).OrderByDescending(r => r.OpenedAt);

    protected override MaintenanceRecord Prepare(MaintenanceRecord record)
    {
        if (record.Technician != null)
            record.Technician.PasswordHash = "";
        return record;
    }

    protected override void CopyValues(MaintenanceRecord source, MaintenanceRecord target)
    {
        target.DroneId = source.DroneId;
        target.MaintenanceType = source.MaintenanceType;
        target.Status = source.Status;
        target.OpenedAt = source.OpenedAt;
        target.CompletedAt = source.CompletedAt;
        target.TechnicianId = source.TechnicianId;
        target.Problem = source.Problem;
        target.WorkPerformed = source.WorkPerformed;
        target.ReplacedParts = source.ReplacedParts;
        target.NextDueDate = source.NextDueDate;
        target.NextDueFlightHours = source.NextDueFlightHours;
        target.Airworthy = source.Airworthy;
    }

    protected override void EnsureCanSave(AppDbContext db, MaintenanceRecord record, MaintenanceRecord? previous)
    {
        if (previous is { Status: "Completed" })
            throw new BusinessRuleException("Tamamlanan bakım kaydı değiştirilemez. Yeni bir bakım kaydı açın.");
        if (previous != null && previous.DroneId != record.DroneId)
            throw new BusinessRuleException("Bakım kaydının İHA'sı değiştirilemez. Kaydı kapatıp doğru İHA için yeni kayıt açın.");

        Drone drone = OperationsGuard.RequireDrone(db, record.DroneId);
        if (record.IsOpen)
        {
            if (db.Flights.Any(f => f.DroneId == drone.Id && f.LandingTime == null))
                throw new BusinessRuleException("İHA şu an havada. Bakım kaydı açmadan önce inişi kaydedin.");
            if (db.Missions.Any(m => m.DroneId == drone.Id && m.Status == MissionWorkflow.InProgress))
                throw new BusinessRuleException("İHA'nın devam eden görevi var. Önce görevi tamamlayın veya iptal edin.");
        }
        if (record.TechnicianId is int technicianId)
        {
            User technician = db.Users.AsNoTracking().FirstOrDefault(u => u.Id == technicianId)
                ?? throw new BusinessRuleException("Seçilen teknisyen bulunamadı.");
            if (!technician.IsActive || technician.Role is not (User.Technician or User.Admin))
                throw new BusinessRuleException($"{technician.FullName} teknisyen olarak atanamaz (etkin teknisyen veya yönetici olmalı).");
        }
    }

    protected override void BeforeSave(AppDbContext db, MaintenanceRecord record, MaintenanceRecord? previous)
    {
        if (record.Status == "Completed")
        {
            record.CompletedAt ??= DateTime.UtcNow;
            record.TechnicianId ??= UserSession.Current?.Id;
        }
        else
            record.CompletedAt = null;
    }

    // İHA durumunu bakım kaydıyla eşler.
    protected override void AfterSave(AppDbContext db, MaintenanceRecord record, MaintenanceRecord? previous)
    {
        Drone? drone = db.Drones.Find(record.DroneId);
        if (drone == null)
            return;
        bool otherOpen = db.MaintenanceRecords.Any(r => r.DroneId == record.DroneId && r.Id != record.Id && r.Status != "Completed");
        string next = record.Status switch
        {
            "Testing" => "Maintenance Test",
            "Completed" => otherOpen ? drone.Status : "Maintenance Completed",
            _ => "Maintenance"
        };
        if (drone.Status != next)
        {
            AuditService.Add(db, "Update", nameof(Drone), drone.Id,
                $"{drone.DisplayName}: {DisplayText.Translate(DisplayText.DroneStatuses, drone.Status)} → {DisplayText.Translate(DisplayText.DroneStatuses, next)} (bakım kaydı)");
            drone.Status = next;
        }
        db.SaveChanges();
    }

    protected override void EnsureCanDelete(AppDbContext db, MaintenanceRecord record)
    {
        if (record.Status == "Completed")
            throw new BusinessRuleException("Tamamlanan bakım kaydı silinemez; bakım geçmişi korunur.");
    }

    protected override string Describe(MaintenanceRecord record, MaintenanceRecord? previous = null) =>
        $"Bakım #{record.Id} · İHA #{record.DroneId} · {DisplayText.Translate(DisplayText.MaintenanceStatuses, record.Status)}";
}
