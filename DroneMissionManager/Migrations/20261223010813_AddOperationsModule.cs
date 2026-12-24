using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DroneMissionManager.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationsModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedLoginCount",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockoutEnd",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Users",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Missions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Missions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MissionType",
                table: "Missions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "PilotId",
                table: "Missions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Missions",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<int>(
                name: "PilotId",
                table: "Flights",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreflightById",
                table: "Flights",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreflightChecks",
                table: "Flights",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "PreflightCompletedAt",
                table: "Flights",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Flights",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<double>(
                name: "AltitudeMeters",
                table: "FlightLogs",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BatteryPercent",
                table: "FlightLogs",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "FlightLogs",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "FlightLogs",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "FlightLogs",
                type: "text",
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.AddColumn<double>(
                name: "SpeedMps",
                table: "FlightLogs",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "FlightLogs",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Drones",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "AuditLog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: true),
                    Username = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Entity = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    EntityId = table.Column<int>(type: "integer", nullable: true),
                    Summary = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Succeeded = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DroneId = table.Column<int>(type: "integer", nullable: false),
                    MaintenanceType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TechnicianId = table.Column<int>(type: "integer", nullable: true),
                    Problem = table.Column<string>(type: "text", nullable: false),
                    WorkPerformed = table.Column<string>(type: "text", nullable: false),
                    ReplacedParts = table.Column<string>(type: "text", nullable: false),
                    NextDueDate = table.Column<DateTime>(type: "date", nullable: true),
                    NextDueFlightHours = table.Column<double>(type: "double precision", nullable: true),
                    Airworthy = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_Drones_DroneId",
                        column: x => x.DroneId,
                        principalTable: "Drones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_Users_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Missions_PilotId",
                table: "Missions",
                column: "PilotId");

            migrationBuilder.CreateIndex(
                name: "IX_Flights_PilotId",
                table: "Flights",
                column: "PilotId");

            migrationBuilder.CreateIndex(
                name: "IX_Flights_PreflightById",
                table: "Flights",
                column: "PreflightById");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_At",
                table: "AuditLog",
                column: "At");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_DroneId_Status",
                table: "MaintenanceRecords",
                columns: new[] { "DroneId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_TechnicianId",
                table: "MaintenanceRecords",
                column: "TechnicianId");

            migrationBuilder.AddForeignKey(
                name: "FK_Flights_Users_PilotId",
                table: "Flights",
                column: "PilotId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Flights_Users_PreflightById",
                table: "Flights",
                column: "PreflightById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Missions_Users_PilotId",
                table: "Missions",
                column: "PilotId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Flights_Users_PilotId",
                table: "Flights");

            migrationBuilder.DropForeignKey(
                name: "FK_Flights_Users_PreflightById",
                table: "Flights");

            migrationBuilder.DropForeignKey(
                name: "FK_Missions_Users_PilotId",
                table: "Missions");

            migrationBuilder.DropTable(
                name: "AuditLog");

            migrationBuilder.DropTable(
                name: "MaintenanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_Missions_PilotId",
                table: "Missions");

            migrationBuilder.DropIndex(
                name: "IX_Flights_PilotId",
                table: "Flights");

            migrationBuilder.DropIndex(
                name: "IX_Flights_PreflightById",
                table: "Flights");

            migrationBuilder.DropColumn(
                name: "FailedLoginCount",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LockoutEnd",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "MissionType",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "PilotId",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Missions");

            migrationBuilder.DropColumn(
                name: "PilotId",
                table: "Flights");

            migrationBuilder.DropColumn(
                name: "PreflightById",
                table: "Flights");

            migrationBuilder.DropColumn(
                name: "PreflightChecks",
                table: "Flights");

            migrationBuilder.DropColumn(
                name: "PreflightCompletedAt",
                table: "Flights");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Flights");

            migrationBuilder.DropColumn(
                name: "AltitudeMeters",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "BatteryPercent",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "SpeedMps",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "FlightLogs");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Drones");
        }
    }
}
