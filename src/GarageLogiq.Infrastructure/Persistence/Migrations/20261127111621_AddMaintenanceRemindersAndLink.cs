using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarageLogiq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMaintenanceRemindersAndLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "maintenance_reminders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    due_at_odometer_km = table.Column<int>(type: "integer", nullable: true),
                    due_on_date = table.Column<DateOnly>(type: "date", nullable: true),
                    interval_km = table.Column<int>(type: "integer", nullable: true),
                    interval_months = table.Column<int>(type: "integer", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_completed = table.Column<bool>(type: "boolean", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at_odometer_km = table.Column<int>(type: "integer", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_maintenance_reminders", x => x.id);
                    table.ForeignKey(
                        name: "fk_maintenance_reminders_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_records_completed_reminder_id",
                table: "maintenance_records",
                column: "completed_reminder_id");

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_reminders_vehicle_id_is_completed",
                table: "maintenance_reminders",
                columns: new[] { "vehicle_id", "is_completed" });

            migrationBuilder.AddForeignKey(
                name: "fk_maintenance_records_maintenance_reminders_completed_reminde",
                table: "maintenance_records",
                column: "completed_reminder_id",
                principalTable: "maintenance_reminders",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_maintenance_records_maintenance_reminders_completed_reminde",
                table: "maintenance_records");

            migrationBuilder.DropTable(
                name: "maintenance_reminders");

            migrationBuilder.DropIndex(
                name: "ix_maintenance_records_completed_reminder_id",
                table: "maintenance_records");
        }
    }
}
