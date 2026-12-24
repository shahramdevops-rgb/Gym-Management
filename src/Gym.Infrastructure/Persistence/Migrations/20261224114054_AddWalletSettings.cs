using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWalletSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "wallet_settings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    min_charge = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    max_charge = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    max_balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wallet_settings", x => x.id);
                    table.CheckConstraint("ck_wallet_settings_limits", "min_charge > 0 AND max_charge > 0 AND max_balance > 0 AND min_charge <= max_charge AND max_charge <= max_balance");
                    table.CheckConstraint("ck_wallet_settings_on_needs_limits", "NOT is_enabled OR num_nulls(min_charge, max_charge, max_balance) = 0");
                    table.CheckConstraint("ck_wallet_settings_single_row", "id = '5d0a7e36-91c4-4b2f-a8d3-6e1f4c9b7205'");
                });

            migrationBuilder.InsertData(
                table: "wallet_settings",
                columns: new[] { "id", "created_at", "created_by", "is_enabled", "max_balance", "max_charge", "min_charge", "updated_at", "updated_by" },
                values: new object[] { new Guid("5d0a7e36-91c4-4b2f-a8d3-6e1f4c9b7205"), new DateTimeOffset(new DateTime(2026, 12, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, null, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "wallet_settings");
        }
    }
}
