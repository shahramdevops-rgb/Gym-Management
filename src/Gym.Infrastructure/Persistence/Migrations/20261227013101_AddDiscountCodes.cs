using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDiscountCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_amount_is_the_price",
                table: "online_payments");

            migrationBuilder.AddColumn<decimal>(
                name: "discount_amount",
                table: "subscriptions",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "discount_code_id",
                table: "subscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "discount_amount",
                table: "online_payments",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "discount_code_id",
                table: "online_payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "discount_codes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    last_day = table.Column<DateOnly>(type: "date", nullable: false),
                    max_uses = table.Column<int>(type: "integer", nullable: true),
                    member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stopped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_discount_codes", x => x.id);
                    table.CheckConstraint("ck_discount_codes_code", "code ~ '^[A-Z0-9]{3,20}$'");
                    table.CheckConstraint("ck_discount_codes_max_uses", "max_uses BETWEEN 1 AND 100000");
                    table.CheckConstraint("ck_discount_codes_value", "value = trunc(value) AND ((kind = 'Percent' AND value BETWEEN 1 AND 99) OR (kind = 'Amount' AND value > 0 AND value <= 100000000))");
                    table.ForeignKey(
                        name: "fk_discount_codes_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_subscriptions_discount_code_member",
                table: "subscriptions",
                columns: new[] { "discount_code_id", "member_id" },
                unique: true,
                filter: "discount_code_id IS NOT NULL AND cancelled_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscriptions_discount",
                table: "subscriptions",
                sql: "(discount_code_id IS NULL AND discount_amount = 0) OR (discount_code_id IS NOT NULL AND discount_amount > 0 AND price > 0 AND NOT is_free AND NOT is_single_session)");

            migrationBuilder.CreateIndex(
                name: "ix_online_payments_discount_code_id",
                table: "online_payments",
                column: "discount_code_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_amount_is_the_price",
                table: "online_payments",
                sql: "amount = session_count * session_price - discount_amount");

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_discount",
                table: "online_payments",
                sql: "(discount_code_id IS NULL AND discount_amount = 0) OR (discount_code_id IS NOT NULL AND discount_amount > 0)");

            migrationBuilder.CreateIndex(
                name: "ix_discount_codes_code",
                table: "discount_codes",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_discount_codes_member_id",
                table: "discount_codes",
                column: "member_id");

            migrationBuilder.AddForeignKey(
                name: "fk_online_payments_discount_codes_discount_code_id",
                table: "online_payments",
                column: "discount_code_id",
                principalTable: "discount_codes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_subscriptions_discount_codes_discount_code_id",
                table: "subscriptions",
                column: "discount_code_id",
                principalTable: "discount_codes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_online_payments_discount_codes_discount_code_id",
                table: "online_payments");

            migrationBuilder.DropForeignKey(
                name: "fk_subscriptions_discount_codes_discount_code_id",
                table: "subscriptions");

            migrationBuilder.DropTable(
                name: "discount_codes");

            migrationBuilder.DropIndex(
                name: "ix_subscriptions_discount_code_member",
                table: "subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscriptions_discount",
                table: "subscriptions");

            migrationBuilder.DropIndex(
                name: "ix_online_payments_discount_code_id",
                table: "online_payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_amount_is_the_price",
                table: "online_payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_online_payments_discount",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "discount_amount",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "discount_code_id",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "discount_amount",
                table: "online_payments");

            migrationBuilder.DropColumn(
                name: "discount_code_id",
                table: "online_payments");

            migrationBuilder.AddCheckConstraint(
                name: "ck_online_payments_amount_is_the_price",
                table: "online_payments",
                sql: "amount = session_count * session_price");
        }
    }
}
