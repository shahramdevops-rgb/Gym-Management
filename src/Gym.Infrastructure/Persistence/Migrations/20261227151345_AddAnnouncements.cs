using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnnouncements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    audience = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ended_within_days = table.Column<int>(type: "integer", nullable: true),
                    member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    last_day = table.Column<DateOnly>(type: "date", nullable: false),
                    discount_code_id = table.Column<Guid>(type: "uuid", nullable: true),
                    taken_back_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcements", x => x.id);
                    table.CheckConstraint("ck_announcements_audience", "audience IN ('ActiveMembers', 'PlanEnded', 'OneMember') AND (audience = 'PlanEnded') = (ended_within_days IS NOT NULL) AND (audience = 'OneMember') = (member_id IS NOT NULL)");
                    table.CheckConstraint("ck_announcements_ended_within_days", "ended_within_days BETWEEN 1 AND 3650");
                    table.CheckConstraint("ck_announcements_words", "btrim(title) <> '' AND btrim(text) <> ''");
                    table.ForeignKey(
                        name: "fk_announcements_discount_codes_discount_code_id",
                        column: x => x.discount_code_id,
                        principalTable: "discount_codes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_announcements_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "seen_announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    announcement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_seen_announcements", x => x.id);
                    table.ForeignKey(
                        name: "fk_seen_announcements_announcements_announcement_id",
                        column: x => x.announcement_id,
                        principalTable: "announcements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_seen_announcements_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_announcements_discount_code_id",
                table: "announcements",
                column: "discount_code_id");

            migrationBuilder.CreateIndex(
                name: "ix_announcements_last_day",
                table: "announcements",
                column: "last_day",
                filter: "taken_back_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_announcements_member_id",
                table: "announcements",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "ix_seen_announcements_announcement_member",
                table: "seen_announcements",
                columns: new[] { "announcement_id", "member_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_seen_announcements_member_id",
                table: "seen_announcements",
                column: "member_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "seen_announcements");

            migrationBuilder.DropTable(
                name: "announcements");
        }
    }
}
