using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowSettledDebtWithoutReceiver : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_received_by",
                table: "payments");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_received_by",
                table: "payments",
                sql: "CASE WHEN received_by_user_id IS NULL THEN kind = 'Payment' AND (method = 'Online' OR (method = 'Wallet' AND (subscription_id IS NOT NULL OR settlement_id IS NOT NULL))) ELSE NOT (kind = 'Payment' AND method = 'Online') END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_received_by",
                table: "payments");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_received_by",
                table: "payments",
                sql: "CASE WHEN received_by_user_id IS NULL THEN kind = 'Payment' AND (method = 'Online' OR (method = 'Wallet' AND subscription_id IS NOT NULL)) ELSE NOT (kind = 'Payment' AND method = 'Online') END");
        }
    }
}
