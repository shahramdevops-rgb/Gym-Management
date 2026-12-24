using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainerCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "certificates",
                table: "trainers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "experience_years",
                table: "trainers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "photo_height",
                table: "trainers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "photo_id",
                table: "trainers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "photo_width",
                table: "trainers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "specialty",
                table: "trainers",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "title",
                table: "trainers",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_trainers_certificates_not_blank",
                table: "trainers",
                sql: "certificates IS NULL OR btrim(certificates) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_trainers_experience_years",
                table: "trainers",
                sql: "experience_years BETWEEN 1 AND 70");

            migrationBuilder.AddCheckConstraint(
                name: "ck_trainers_photo_with_size",
                table: "trainers",
                sql: "num_nonnulls(photo_id, photo_width, photo_height) IN (0, 3) AND photo_width > 0 AND photo_height > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_trainers_specialty_not_blank",
                table: "trainers",
                sql: "specialty IS NULL OR btrim(specialty) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_trainers_title_not_blank",
                table: "trainers",
                sql: "title IS NULL OR btrim(title) <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_trainers_certificates_not_blank",
                table: "trainers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_trainers_experience_years",
                table: "trainers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_trainers_photo_with_size",
                table: "trainers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_trainers_specialty_not_blank",
                table: "trainers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_trainers_title_not_blank",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "certificates",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "experience_years",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "photo_height",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "photo_id",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "photo_width",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "specialty",
                table: "trainers");

            migrationBuilder.DropColumn(
                name: "title",
                table: "trainers");
        }
    }
}
