using Gym.Domain.Common;

namespace Gym.Domain.Bookings;

/// <summary>One weekly session a student picked in a <see cref="ScheduleRequest"/>: the trainer's session from <see cref="Start"/> to <see cref="End"/> on every <see cref="Day"/>.</summary>
public sealed class ScheduleRequestSlot : Entity
{
    // For EF Core.
    private ScheduleRequestSlot()
    {
    }

    public Guid RequestId { get; private set; }

    public DayOfWeek Day { get; private set; }

    public TimeOnly Start { get; private set; }

    public TimeOnly End { get; private set; }

    internal static ScheduleRequestSlot For(Guid requestId, WeeklySlot slot) => new()
    {
        RequestId = requestId,
        Day = slot.Day,
        Start = slot.Start,
        End = slot.End,
    };

    public WeeklySlot ToWeekly() => new(Day, Start, End);
}
