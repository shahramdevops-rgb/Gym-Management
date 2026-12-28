using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBroadcastGroupsAndCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sms_broadcasts_audience",
                table: "sms_broadcasts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sms_broadcasts_stop_reason",
                table: "sms_broadcasts");

            migrationBuilder.AddColumn<Guid>(
                name: "discount_code_id",
                table: "sms_broadcasts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ended_within_days",
                table: "sms_broadcasts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "member_id",
                table: "sms_broadcasts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_sms_broadcasts_discount_code_id",
                table: "sms_broadcasts",
                column: "discount_code_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_broadcasts_member_id",
                table: "sms_broadcasts",
                column: "member_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sms_broadcasts_audience",
                table: "sms_broadcasts",
                sql: "audience IN ('ActiveMembers', 'MembersWithUsablePlan', 'PlanEnded', 'OneMember') AND (audience = 'PlanEnded') = (ended_within_days IS NOT NULL) AND (audience = 'OneMember') = (member_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sms_broadcasts_ended_within_days",
                table: "sms_broadcasts",
                sql: "ended_within_days BETWEEN 1 AND 3650");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sms_broadcasts_stop_reason",
                table: "sms_broadcasts",
                sql: "(status = 'Stopped' AND stop_reason IN ('CreditExhausted', 'OutsideSendingHours', 'TurnedOff', 'Error', 'TooLong', 'CodeNotWorking')) OR (status <> 'Stopped' AND stop_reason IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_sms_broadcasts_discount_codes_discount_code_id",
                table: "sms_broadcasts",
                column: "discount_code_id",
                principalTable: "discount_codes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sms_broadcasts_members_member_id",
                table: "sms_broadcasts",
                column: "member_id",
                principalTable: "members",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_sms_broadcasts_discount_codes_discount_code_id",
                table: "sms_broadcasts");

            migrationBuilder.DropForeignKey(
                name: "fk_sms_broadcasts_members_member_id",
                table: "sms_broadcasts");

            migrationBuilder.DropIndex(
                name: "ix_sms_broadcasts_discount_code_id",
                table: "sms_broadcasts");

            migrationBuilder.DropIndex(
                name: "ix_sms_broadcasts_member_id",
                table: "sms_broadcasts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sms_broadcasts_audience",
                table: "sms_broadcasts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sms_broadcasts_ended_within_days",
                table: "sms_broadcasts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sms_broadcasts_stop_reason",
                table: "sms_broadcasts");

            migrationBuilder.DropColumn(
                name: "discount_code_id",
                table: "sms_broadcasts");

            migrationBuilder.DropColumn(
                name: "ended_within_days",
                table: "sms_broadcasts");

            migrationBuilder.DropColumn(
                name: "member_id",
                table: "sms_broadcasts");

            // The groups and the reason that did not exist before become the nearest that did, so going back
            // refuses no row.
            migrationBuilder.Sql("UPDATE sms_broadcasts SET audience = 'ActiveMembers' WHERE audience IN ('PlanEnded', 'OneMember')");
            migrationBuilder.Sql("UPDATE sms_broadcasts SET stop_reason = 'Error' WHERE stop_reason = 'CodeNotWorking'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sms_broadcasts_audience",
                table: "sms_broadcasts",
                sql: "audience IN ('ActiveMembers', 'MembersWithUsablePlan')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sms_broadcasts_stop_reason",
                table: "sms_broadcasts",
                sql: "(status = 'Stopped' AND stop_reason IN ('CreditExhausted', 'OutsideSendingHours', 'TurnedOff', 'Error', 'TooLong')) OR (status <> 'Stopped' AND stop_reason IS NULL)");
        }
    }
}
