using Gym.Domain.Attendances;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>last_entry_schedules</c> table: one row, seeded by the migration with every day empty
/// (BUSINESS_RULES.md §7 <i>Last entry</i>). The rules live in <see cref="LastEntrySchedule"/>; the
/// database repeats the ones it can check.
/// </summary>
public sealed class LastEntryScheduleConfiguration : IEntityTypeConfiguration<LastEntrySchedule>
{
    private static readonly string[] Days = ["saturday", "sunday", "monday", "tuesday", "wednesday", "thursday", "friday"];

    public void Configure(EntityTypeBuilder<LastEntrySchedule> builder)
    {
        builder.ToTable("last_entry_schedules", table =>
        {
            // One row, ever: the id is fixed, so a second row cannot be inserted even by hand.
            table.HasCheckConstraint("ck_last_entry_schedules_single_row", $"id = '{LastEntrySchedule.TheId}'");

            // Each day is empty, or a time from 12:00 to 22:55 on a five-minute step: the same rule
            // as LastEntrySchedule.CheckTime, so a hand-written UPDATE cannot set 03:07.
            table.HasCheckConstraint("ck_last_entry_schedules_times", string.Join(" AND ", Days.Select(TimeRule)));
        });

        builder.Property(schedule => schedule.Version).IsRowVersion();

        // An anonymous object, because every setter on the entity is private (the same as the price
        // list). Every day starts empty: no limit, as the gym worked before the rule.
        builder.HasData(new
        {
            Id = LastEntrySchedule.TheId,
            CreatedAt = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero),
        });
    }

    private static string TimeRule(string day) =>
        $"({day} IS NULL OR ({day} BETWEEN TIME '{LastEntrySchedule.Earliest:HH\\:mm}' AND TIME '{LastEntrySchedule.Latest:HH\\:mm}'"
        + $" AND date_trunc('minute', {day}::interval) = {day}::interval"
        + $" AND extract(minute FROM {day})::int % {LastEntrySchedule.MinuteStep} = 0))";
}
