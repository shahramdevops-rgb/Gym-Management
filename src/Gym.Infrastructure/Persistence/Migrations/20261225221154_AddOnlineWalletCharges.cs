using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnlineWalletCharges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_online_enabled",
                table: "wallet_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<decimal>(
                name: "session_price",
                table: "online_payments",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<int>(
                name: "session_count",
                table: "online_payments",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.UpdateData(
                table: "wallet_settings",
                keyColumn: "id",
                keyValue: new Guid("5d0a7e36-91c4-4b2f-a8d3-6e1f4c9b7205"),
                column: "is_online_enabled",
                value: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_wallet_settings_online_needs_on",
                table: "wallet_settings",
                sql: "NOT is_online_enabled OR is_enabled");

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_plan_or_charge",
                table: "online_payments",
                sql: "(session_count IS NULL) = (session_price IS NULL) AND (session_count IS NOT NULL OR refund_payment_id IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_wallet_settings_online_needs_on",
                table: "wallet_settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_plan_or_charge",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "is_online_enabled",
                table: "wallet_settings");

            migrationBuilder.AlterColumn<decimal>(
                name: "session_price",
                table: "online_payments",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "session_count",
                table: "online_payments",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
