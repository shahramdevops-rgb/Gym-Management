using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFreePlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "free_reason",
                table: "subscriptions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_free",
                table: "subscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscriptions_free",
                table: "subscriptions",
                sql: "(is_free AND price = 0 AND NOT is_single_session AND free_reason IS NOT NULL AND btrim(free_reason) <> '') OR (NOT is_free AND free_reason IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_subscriptions_free",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "free_reason",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "is_free",
                table: "subscriptions");
        }
    }
}
