using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDebtPaymentsOnline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "purpose",
                table: "online_payments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "online_payment_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    online_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    service_charge_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cafe_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_online_payment_items", x => x.id);
                    table.CheckConstraint("ck_online_payment_items_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_online_payment_items_one_target", "num_nonnulls(subscription_id, service_charge_id, cafe_order_id) = 1");
                    table.ForeignKey(
                        name: "fk_online_payment_items_cafe_orders_cafe_order_id",
                        column: x => x.cafe_order_id,
                        principalTable: "cafe_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_payment_items_online_payments_online_payment_id",
                        column: x => x.online_payment_id,
                        principalTable: "online_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_payment_items_service_charges_service_charge_id",
                        column: x => x.service_charge_id,
                        principalTable: "service_charges",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_payment_items_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "online_refunds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    online_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    refund_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tracking_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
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

            // What each payment so far was for: a wallet's charge is the one without sessions (§18).
            migrationBuilder.Sql("UPDATE online_payments SET purpose = CASE WHEN session_count IS NULL THEN 'WalletCharge' ELSE 'Plan' END;");

            // The refunds so far, before their columns go: each gave back its purchase's one payment.
            migrationBuilder.Sql(
                """
                INSERT INTO online_refunds
                    (id, online_payment_id, payment_id, refund_payment_id, tracking_number, sent_at, sent_by_user_id, created_at, created_by)
                SELECT gen_random_uuid(), online.id, online.payment_id, online.refund_payment_id,
                    online.refund_tracking_number, online.refund_sent_at, online.refund_sent_by_user_id, refund.created_at, refund.created_by
                FROM online_payments online
                JOIN payments refund ON refund.id = online.refund_payment_id;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_purpose",
                table: "online_payments",
                sql: "purpose IN ('Plan', 'WalletCharge', 'Debt') AND (purpose = 'Plan') = (session_count IS NOT NULL) AND (purpose = 'Plan') = (session_price IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_online_payment_items_cafe_order_id",
                table: "online_payment_items",
                column: "cafe_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_online_payment_items_online_payment_id",
                table: "online_payment_items",
                column: "online_payment_id");

            migrationBuilder.CreateIndex(
                name: "ix_online_payment_items_service_charge_id",
                table: "online_payment_items",
                column: "service_charge_id");

            migrationBuilder.CreateIndex(
                name: "ix_online_payment_items_subscription_id",
                table: "online_payment_items",
                column: "subscription_id");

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
                name: "ck_online_payments_plan_or_charge",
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_purpose",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "purpose",
                table: "online_payments");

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

            // A debt paid online has nowhere to keep its refunds in the old shape; a plan's one goes back.
            migrationBuilder.Sql(
                """
                UPDATE online_payments
                SET refund_payment_id = refund.refund_payment_id, refund_tracking_number = refund.tracking_number,
                    refund_sent_at = refund.sent_at, refund_sent_by_user_id = refund.sent_by_user_id
                FROM online_refunds refund
                WHERE refund.online_payment_id = online_payments.id AND online_payments.session_count IS NOT NULL;
                """);

            migrationBuilder.DropTable(
                name: "online_payment_items");

            migrationBuilder.DropTable(
                name: "online_refunds");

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
                name: "ck_online_payments_plan_or_charge",
                table: "online_payments",
                sql: "(session_count IS NULL) = (session_price IS NULL) AND (session_count IS NOT NULL OR refund_payment_id IS NULL)");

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
    }
}
