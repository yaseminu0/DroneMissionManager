
using System;
using Microsoft.EntityFrameworkCore;
using DroneMissionManager.Models;

namespace DroneMissionManager.Data
{
    public class AppDbContext : DbContext
    {
        public DbSet<Drone> Drones { get; set; } = null!;
        public DbSet<Mission> Missions { get; set; } = null!;
        public DbSet<Flight> Flights { get; set; } = null!;
        public DbSet<FlightLog> FlightLogs { get; set; } = null!;

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<MaintenanceRecord> MaintenanceRecords { get; set; } = null!;
        public DbSet<AuditEntry> AuditLog { get; set; } = null!;

        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                string? connectionString =
                    Environment.GetEnvironmentVariable(
                        "DRONE_DB_CONNECTION");

                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    throw new DroneMissionManager.Common.BusinessRuleException(
                        "DRONE_DB_CONNECTION ortam değişkeni tanımlanmamış.");
                }

                optionsBuilder.UseNpgsql(connectionString);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Drone serial number must be unique
            modelBuilder.Entity<Drone>()
                .HasIndex(d => d.SerialNumber)
                .IsUnique();

            // Kullanıcı adı ve e-posta ile giriş yapılır; ikisi de benzersizdir.
            modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
            modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();

            // Mission dates are stored without timezone.
            // DateTime Kind is normalized automatically.
            modelBuilder.Entity<Mission>()
                .Property(m => m.PlannedStartDate)
                .HasColumnType("timestamp without time zone")
                .HasConversion(
                    value => DateTime.SpecifyKind(
                        value, DateTimeKind.Unspecified),
                    value => DateTime.SpecifyKind(
                        value, DateTimeKind.Unspecified));

            modelBuilder.Entity<Mission>()
                .Property(m => m.PlannedEndDate)
                .HasColumnType("timestamp without time zone")
                .HasConversion(
                    value => DateTime.SpecifyKind(
                        value, DateTimeKind.Unspecified),
                    value => DateTime.SpecifyKind(
                        value, DateTimeKind.Unspecified));

            // Drone - Flight relationship
            modelBuilder.Entity<Drone>()
                .HasMany<Flight>()
                .WithOne(f => f.Drone)
                .HasForeignKey(f => f.DroneId)
                .OnDelete(DeleteBehavior.Restrict);

            // Mission - Flight relationship
            modelBuilder.Entity<Mission>()
                .HasMany<Flight>()
                .WithOne(f => f.Mission)
                .HasForeignKey(f => f.MissionId)
                .OnDelete(DeleteBehavior.SetNull);

            // Flight - FlightLog relationship
            modelBuilder.Entity<Flight>()
                .HasMany<FlightLog>()
                .WithOne(log => log.Flight)
                .HasForeignKey(log => log.FlightId)
                .OnDelete(DeleteBehavior.Cascade);

            // Pilot ve teknisyen bağlantıları: kullanıcılar silinmez (devre dışı bırakılır),
            // yine de bağlı kayıt varken kullanıcı satırının silinmesi engellenir.
            modelBuilder.Entity<Mission>()
                .HasOne(m => m.Pilot).WithMany()
                .HasForeignKey(m => m.PilotId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Flight>()
                .HasOne(f => f.Pilot).WithMany()
                .HasForeignKey(f => f.PilotId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Flight>()
                .HasOne<User>().WithMany()
                .HasForeignKey(f => f.PreflightById)
                .OnDelete(DeleteBehavior.Restrict);

            // Bakım geçmişi İHA'ya bağlıdır; geçmişi olan İHA silinemez.
            modelBuilder.Entity<MaintenanceRecord>(entity =>
            {
                entity.HasOne(r => r.Drone).WithMany()
                    .HasForeignKey(r => r.DroneId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(r => r.Technician).WithMany()
                    .HasForeignKey(r => r.TechnicianId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(r => new { r.DroneId, r.Status });
                entity.Property(r => r.MaintenanceType).HasMaxLength(40);
                entity.Property(r => r.Status).HasMaxLength(20);
                // Takvim günü: saat dilimi yoktur (yerel tarih olarak girilir ve gösterilir).
                entity.Property(r => r.NextDueDate).HasColumnType("date");
            });

            modelBuilder.Entity<AuditEntry>(entity =>
            {
                entity.ToTable("AuditLog");
                entity.HasIndex(a => a.At);
                entity.Property(a => a.Username).HasMaxLength(60);
                entity.Property(a => a.Action).HasMaxLength(40);
                entity.Property(a => a.Entity).HasMaxLength(40);
                entity.Property(a => a.Summary).HasMaxLength(400);
            });

            modelBuilder.Entity<Mission>().Property(m => m.MissionType).HasDefaultValue("");
            modelBuilder.Entity<FlightLog>().Property(l => l.Source).HasDefaultValue("Manual");
            modelBuilder.Entity<Flight>().Property(f => f.PreflightChecks).HasDefaultValue("");

            // İyimser eşzamanlılık: her varlığın Version özelliği PostgreSQL'in xmin sistem
            // sütununa eşlenir (fiziksel sütun eklenmez).
            foreach (Type type in new[] { typeof(Drone), typeof(Mission), typeof(Flight), typeof(FlightLog), typeof(User), typeof(MaintenanceRecord) })
                modelBuilder.Entity(type).Property(nameof(EntityBase.Version)).IsRowVersion();
        }
    }
}
