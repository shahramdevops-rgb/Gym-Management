using Gym.Domain.Attendances;

namespace Gym.Application.Attendances.LastEntry;

/// <summary>
/// The last entry of each day, Saturday first; <c>null</c> where the day has no limit
/// (BUSINESS_RULES.md §7 <i>Last entry</i>).
/// </summary>
/// <param name="Version">Sent back with an edit, so an edit made on stale times is refused.</param>
public sealed record LastEntryResponse(
    TimeOnly? Saturday,
    TimeOnly? Sunday,
    TimeOnly? Monday,
    TimeOnly? Tuesday,
    TimeOnly? Wednesday,
    TimeOnly? Thursday,
    TimeOnly? Friday,
    uint Version)
{
    public static LastEntryResponse From(LastEntrySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        return new LastEntryResponse(
            schedule.Saturday,
            schedule.Sunday,
            schedule.Monday,
            schedule.Tuesday,
            schedule.Wednesday,
            schedule.Thursday,
            schedule.Friday,
            schedule.Version);
    }
}
