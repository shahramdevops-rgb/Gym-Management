using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>monthly_top_students</c> table: the students the nightly run told they were among their
/// trainer's top three of a Jalali month (BUSINESS_RULES.md §15 <i>The month's top students</i>, task
/// 15.7t). A student is told once per trainer and month, held by the unique index.
/// </summary>
public sealed class MonthlyTopStudentConfiguration : IEntityTypeConfiguration<MonthlyTopStudent>
{
    public void Configure(EntityTypeBuilder<MonthlyTopStudent> builder)
    {
        builder.ToTable("monthly_top_students", table =>
        {
            table.HasCheckConstraint("ck_monthly_top_students_month", "month BETWEEN 1 AND 12");
            table.HasCheckConstraint("ck_monthly_top_students_place", $"place BETWEEN 1 AND {TopStudents.Places}");

            // At least one session on time (TopStudents.Rank), and the parts within the sessions.
            table.HasCheckConstraint(
                "ck_monthly_top_students_counts",
                "on_time >= 1 AND absent >= 0 AND on_time + absent <= sessions");
        });

        builder.HasOne<Trainer>().WithMany().HasForeignKey(row => row.TrainerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Member>().WithMany().HasForeignKey(row => row.MemberId).OnDelete(DeleteBehavior.Restrict);

        // Worked out from the counts, never stored.
        builder.Ignore(row => row.Percent);

        // One row per trainer, month and student; the trainer's «برترهای ماه» reads a month's.
        builder.HasIndex(row => new { row.TrainerId, row.Year, row.Month, row.MemberId }).IsUnique();

        // The member's home: their rows not seen yet.
        builder.HasIndex(row => new { row.MemberId, row.AnnouncedOn }).HasFilter("seen_at IS NULL");
    }
}
