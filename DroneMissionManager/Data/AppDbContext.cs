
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
        }
    }
}
