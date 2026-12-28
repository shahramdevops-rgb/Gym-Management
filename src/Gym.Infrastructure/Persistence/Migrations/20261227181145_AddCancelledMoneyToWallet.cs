using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCancelledMoneyToWallet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "arrived_by",
                table: "payments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "undoes_payment_id",
                table: "payments",
                type: "uuid",
                nullable: true);

            // Written by hand. The money of what was paid online and cancelled so far goes on its member's
            // wallet, as it does from now on. The server had none of it when this was written, and no row is
            // refused if it ever has. What had been sent to a card already leaves the wallet again, with the
            // number and the moment of its transfer.
            migrationBuilder.Sql(
                """
                UPDATE payments refund
                SET method = 'Wallet', arrived_by = 'Online',
                    wallet_member_id = COALESCE(
                        (SELECT member_id FROM subscriptions WHERE id = refund.subscription_id),
                        (SELECT member_id FROM service_charges WHERE id = refund.service_charge_id),
                        (SELECT member_id FROM cafe_orders WHERE id = refund.cafe_order_id))
                WHERE refund.kind = 'Refund' AND refund.method = 'Online';
                """);
            migrationBuilder.Sql(
                """
                INSERT INTO payments
                    (id, wallet_member_id, wallet_request_id, kind, amount, method, reference_number, paid_at,
                     received_by_user_id, reason, created_at, created_by)
                SELECT gen_random_uuid(), refund.wallet_member_id, gen_random_uuid(), 'Refund', refund.amount, 'BankTransfer',
                    online.tracking_number, online.sent_at, online.sent_by_user_id, refund.reason, online.sent_at, online.sent_by_user_id
                FROM online_refunds online
                JOIN payments refund ON refund.id = online.refund_payment_id
                WHERE online.sent_at IS NOT NULL;
                """);

            migrationBuilder.DropTable(
                name: "online_refunds");

            migrationBuilder.CreateIndex(
                name: "ix_payments_undoes_payment_id",
                table: "payments",
                column: "undoes_payment_id",
                unique: true,
                filter: "undoes_payment_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_arrived_by",
                table: "payments",
                sql: "arrived_by IS NULL OR (kind = 'Refund' AND method = 'Wallet' AND arrived_by <> 'Wallet')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_no_refund_online",
                table: "payments",
                sql: "kind = 'Payment' OR method <> 'Online'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_undoes",
                table: "payments",
                sql: "undoes_payment_id IS NULL OR (kind = 'Refund' AND method IN ('Cash', 'Card', 'BankTransfer') AND num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 1)");

            migrationBuilder.AddForeignKey(
                name: "fk_payments_payments_undoes_payment_id",
                table: "payments",
                column: "undoes_payment_id",
                principalTable: "payments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_payments_payments_undoes_payment_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_undoes_payment_id",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_arrived_by",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_no_refund_online",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_undoes",
                table: "payments");

            // Written by hand. Back to money given back the way it came. The list of money still to be sent to a
            // card starts empty, because what the Owner gave back from a wallet since is not tied to a cancel.
            migrationBuilder.Sql(
                """
                UPDATE payments SET method = arrived_by, wallet_member_id = NULL WHERE arrived_by IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "arrived_by",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "undoes_payment_id",
                table: "payments");

            migrationBuilder.CreateTable(
                name: "online_refunds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    online_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    refund_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tracking_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_online_refunds", x => x.id);
                    table.CheckConstraint("ck_online_refunds_sent", "num_nonnulls(tracking_number, sent_at, sent_by_user_id) IN (0, 3)");
                    table.CheckConstraint("ck_online_refunds_two_payments", "refund_payment_id <> payment_id");
                    table.ForeignKey(
                        name: "fk_online_refunds_asp_net_users_sent_by_user_id",
                        column: x => x.sent_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_refunds_online_payments_online_payment_id",
                        column: x => x.online_payment_id,
                        principalTable: "online_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_refunds_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_refunds_payments_refund_payment_id",
                        column: x => x.refund_payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_online_refunds_online_payment_id",
                table: "online_refunds",
                column: "online_payment_id");

            migrationBuilder.CreateIndex(
                name: "ix_online_refunds_payment_id",
                table: "online_refunds",
                column: "payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_refunds_refund_payment_id",
                table: "online_refunds",
                column: "refund_payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_refunds_sent_by_user_id",
                table: "online_refunds",
                column: "sent_by_user_id");
        }
    }
}
