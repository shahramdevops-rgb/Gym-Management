using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnlinePayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "received_by_user_id",
                table: "payments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateTable(
                name: "online_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_count = table.Column<int>(type: "integer", nullable: false),
                    session_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    authority = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reference_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    card_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    settled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_online_payments", x => x.id);
                    table.CheckConstraint("ck_online_payments_accepted_at", "(status <> 'Paid' OR accepted_at IS NOT NULL) AND (accepted_at IS NULL OR status IN ('Open', 'Paid'))");
                    table.CheckConstraint("ck_online_payments_amount_is_the_price", "amount = session_count * session_price");
                    table.CheckConstraint("ck_online_payments_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_online_payments_paid_at_the_bank", "authority IS NOT NULL OR (status IN ('Open', 'Failed') AND accepted_at IS NULL)");
                    table.CheckConstraint("ck_online_payments_paid_with_payment", "(status = 'Paid') = (payment_id IS NOT NULL)");
                    table.CheckConstraint("ck_online_payments_session_count", "session_count BETWEEN 5 AND 30");
                    table.CheckConstraint("ck_online_payments_settled_at", "(status = 'Open') = (settled_at IS NULL)");
                    table.CheckConstraint("ck_online_payments_status", "status IN ('Open', 'Paid', 'Failed', 'NotAccepted')");
                    table.ForeignKey(
                        name: "fk_online_payments_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_online_payments_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_received_by",
                table: "payments",
                sql: "(received_by_user_id IS NULL) = (kind = 'Payment' AND method = 'Online')");

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_authority",
                table: "online_payments",
                column: "authority",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_member_id",
                table: "online_payments",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_payment_id",
                table: "online_payments",
                column: "payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_started_at",
                table: "online_payments",
                column: "started_at",
                filter: "status IN ('Open', 'Failed')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "online_payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_received_by",
                table: "payments");

            migrationBuilder.AlterColumn<Guid>(
                name: "received_by_user_id",
                table: "payments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
