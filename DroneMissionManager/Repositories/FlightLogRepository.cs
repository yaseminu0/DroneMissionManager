using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class FlightLogRepository : RepositoryBase<FlightLog>
    {
        // Günlük zamanı uçuş aralığının en çok bu kadar dışına taşabilir (hazırlık / iniş sonrası).
        public static readonly TimeSpan Margin = TimeSpan.FromMinutes(30);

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
            target.AltitudeMeters = source.AltitudeMeters;
            target.SpeedMps = source.SpeedMps;
            target.BatteryPercent = source.BatteryPercent;
            target.Latitude = source.Latitude;
            target.Longitude = source.Longitude;
            target.Source = source.Source;
        }

        protected override void EnsureCanSave(AppDbContext db, FlightLog log, FlightLog? previous)
        {
            Flight flight = db.Flights.AsNoTracking().FirstOrDefault(f => f.Id == log.FlightId)
                ?? throw new BusinessRuleException("Seçilen uçuş bulunamadı.");
            if (log.RecordedAt > DateTime.UtcNow + OperationsClock.FutureTolerance)
                throw new BusinessRuleException("Günlük zamanı gelecekte olamaz.");
            bool timeChanged = previous == null || previous.RecordedAt != log.RecordedAt || previous.FlightId != log.FlightId;
            DateTime latest = (flight.LandingTime ?? DateTime.UtcNow) + Margin;
            if (timeChanged && (log.RecordedAt < flight.TakeoffTime - Margin || log.RecordedAt > latest))
                throw new BusinessRuleException(
                    $"Günlük zamanı {flight.FlightNumber} uçuşunun zaman aralığının dışında " +
                    $"({flight.TakeoffTime.ToLocalTime():dd.MM HH:mm} - {(flight.LandingTime?.ToLocalTime().ToString("dd.MM HH:mm") ?? "havada")}, ±{Margin.TotalMinutes:0} dk).");
        }

        // Toplu aktarım: bütün satırlar tek işlemde doğrulanır ve eklenir; biri hatalıysa hiçbiri eklenmez.
        public int AddRange(IReadOnlyList<FlightLog> logs)
        {
            UserSession.DemandEdit(Area);
            using var db = new AppDbContext();
            using var transaction = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable);
            foreach (FlightLog log in logs)
            {
                log.Validate();
                EnsureCanSave(db, log, null);
            }
            db.FlightLogs.AddRange(logs);
            db.SaveChanges();
            AuditService.Add(db, "Import", nameof(FlightLog), logs.FirstOrDefault()?.FlightId,
                $"{logs.Count} günlük satırı dosyadan aktarıldı (uçuş #{logs.FirstOrDefault()?.FlightId})");
            db.SaveChanges();
            transaction.Commit();
            return logs.Count;
        }
    }
}
