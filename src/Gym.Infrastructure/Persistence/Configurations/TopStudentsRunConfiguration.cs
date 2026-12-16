using Gym.Domain.Coaching;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>top_students_runs</c> table: the Jalali months the nightly run has told (task 15.7t), each
/// once, held by the unique index even when two runs meet.
/// </summary>
public sealed class TopStudentsRunConfiguration : IEntityTypeConfiguration<TopStudentsRun>
{
    public void Configure(EntityTypeBuilder<TopStudentsRun> builder)
    {
        builder.ToTable("top_students_runs", table =>
            table.HasCheckConstraint("ck_top_students_runs_month", "month BETWEEN 1 AND 12"));

        builder.HasIndex(run => new { run.Year, run.Month }).IsUnique();
    }
}
