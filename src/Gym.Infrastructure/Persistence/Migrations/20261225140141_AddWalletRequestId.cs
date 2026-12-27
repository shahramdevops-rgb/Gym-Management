using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWalletRequestId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "wallet_request_id",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_wallet_request_id",
                table: "payments",
                column: "wallet_request_id",
                unique: true,
                filter: "wallet_request_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_wallet_request_only_for_wallet",
                table: "payments",
                sql: "wallet_request_id IS NULL OR num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_payments_wallet_request_id",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_wallet_request_only_for_wallet",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "wallet_request_id",
                table: "payments");
        }
    }
}
