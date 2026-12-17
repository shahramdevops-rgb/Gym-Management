using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPastStudents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "moved_to_past_on",
                table: "trainer_links",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_trainer_links_moved_to_past_on_not_before_started_on",
                table: "trainer_links",
                sql: "moved_to_past_on IS NULL OR moved_to_past_on >= started_on");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_trainer_links_moved_to_past_on_not_before_started_on",
                table: "trainer_links");

            migrationBuilder.DropColumn(
                name: "moved_to_past_on",
                table: "trainer_links");
        }
    }
}
