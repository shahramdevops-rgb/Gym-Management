using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLastEntrySchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "last_entry_schedules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    saturday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    sunday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    monday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    tuesday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    wednesday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    thursday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    friday = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_last_entry_schedules", x => x.id);
                    table.CheckConstraint("ck_last_entry_schedules_single_row", "id = '8b2e4c71-5a3d-4f96-b0e8-2c7d9a1f6e53'");
                    table.CheckConstraint("ck_last_entry_schedules_times", "(saturday IS NULL OR (saturday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', saturday::interval) = saturday::interval AND extract(minute FROM saturday)::int % 5 = 0)) AND (sunday IS NULL OR (sunday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', sunday::interval) = sunday::interval AND extract(minute FROM sunday)::int % 5 = 0)) AND (monday IS NULL OR (monday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', monday::interval) = monday::interval AND extract(minute FROM monday)::int % 5 = 0)) AND (tuesday IS NULL OR (tuesday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', tuesday::interval) = tuesday::interval AND extract(minute FROM tuesday)::int % 5 = 0)) AND (wednesday IS NULL OR (wednesday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', wednesday::interval) = wednesday::interval AND extract(minute FROM wednesday)::int % 5 = 0)) AND (thursday IS NULL OR (thursday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', thursday::interval) = thursday::interval AND extract(minute FROM thursday)::int % 5 = 0)) AND (friday IS NULL OR (friday BETWEEN TIME '12:00' AND TIME '22:55' AND date_trunc('minute', friday::interval) = friday::interval AND extract(minute FROM friday)::int % 5 = 0))");
                });

            migrationBuilder.InsertData(
                table: "last_entry_schedules",
                columns: new[] { "id", "created_at", "created_by", "friday", "monday", "saturday", "sunday", "thursday", "tuesday", "updated_at", "updated_by", "wednesday" },
                values: new object[] { new Guid("8b2e4c71-5a3d-4f96-b0e8-2c7d9a1f6e53"), new DateTimeOffset(new DateTime(2026, 12, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, null, null, null, null, null, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "last_entry_schedules");
        }
    }
}
