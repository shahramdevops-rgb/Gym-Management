using Gym.Domain.Bookings;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>The <c>schedule_request_slots</c> table: the weekly sessions a student picked (task 15.6d).</summary>
public sealed class ScheduleRequestSlotConfiguration : IEntityTypeConfiguration<ScheduleRequestSlot>
{
    public void Configure(EntityTypeBuilder<ScheduleRequestSlot> builder)
    {
        builder.ToTable("schedule_request_slots", table =>
        {
            // DayOfWeek's numbers: 0 is Sunday, 6 Saturday.
            table.HasCheckConstraint("ck_schedule_request_slots_day", "day BETWEEN 0 AND 6");
            TimetableSessionColumns.AddTimeChecks(table, "schedule_request_slots");
        });

        // Made in C# (Entity), and added through the request's list, as a fixed schedule's are.
        builder.Property(slot => slot.Id).ValueGeneratedNever();

        TimetableSessionColumns.Map(builder, slot => slot.Start, slot => slot.End);

        // One session a day at most (BUSINESS_RULES.md §15): the database holds it too.
        builder.HasIndex(slot => new { slot.RequestId, slot.Day }).IsUnique();
    }
}
