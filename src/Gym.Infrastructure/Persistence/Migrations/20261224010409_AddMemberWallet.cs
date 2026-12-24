using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberWallet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_one_target",
                table: "payments");

            migrationBuilder.AddColumn<Guid>(
                name: "wallet_member_id",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_wallet_member_id",
                table: "payments",
                column: "wallet_member_id",
                filter: "wallet_member_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_one_target",
                table: "payments",
                sql: "(num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 1 AND (method = 'Wallet') = (wallet_member_id IS NOT NULL)) OR (num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 0 AND wallet_member_id IS NOT NULL AND method <> 'Wallet' AND settlement_id IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_payments_members_wallet_member_id",
                table: "payments",
                column: "wallet_member_id",
                principalTable: "members",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_payments_members_wallet_member_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_wallet_member_id",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_one_target",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "wallet_member_id",
                table: "payments");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_one_target",
                table: "payments",
                sql: "num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 1");
        }
    }
}
