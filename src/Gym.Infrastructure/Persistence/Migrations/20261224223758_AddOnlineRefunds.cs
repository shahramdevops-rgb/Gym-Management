using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnlineRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "refund_payment_id",
                table: "online_payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "refund_sent_at",
                table: "online_payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "refund_sent_by_user_id",
                table: "online_payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "refund_tracking_number",
                table: "online_payments",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_refund_payment_id",
                table: "online_payments",
                column: "refund_payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_refund_sent_by_user_id",
                table: "online_payments",
                column: "refund_sent_by_user_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_refund_of_paid",
                table: "online_payments",
                sql: "refund_payment_id IS NULL OR (status = 'Paid' AND refund_payment_id <> payment_id)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_refund_sent",
                table: "online_payments",
                sql: "num_nonnulls(refund_tracking_number, refund_sent_at, refund_sent_by_user_id) IN (0, 3) AND (refund_sent_at IS NULL OR refund_payment_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_online_payments_asp_net_users_refund_sent_by_user_id",
                table: "online_payments",
                column: "refund_sent_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_online_payments_payments_refund_payment_id",
                table: "online_payments",
                column: "refund_payment_id",
                principalTable: "payments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_online_payments_asp_net_users_refund_sent_by_user_id",
                table: "online_payments");

            migrationBuilder.DropForeignKey(
                name: "fk_online_payments_payments_refund_payment_id",
                table: "online_payments");

            migrationBuilder.DropIndex(
                name: "ix_online_payments_refund_payment_id",
                table: "online_payments");

            migrationBuilder.DropIndex(
                name: "ix_online_payments_refund_sent_by_user_id",
                table: "online_payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_refund_of_paid",
                table: "online_payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_refund_sent",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "refund_payment_id",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "refund_sent_at",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "refund_sent_by_user_id",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "refund_tracking_number",
                table: "online_payments");
        }
    }
}
