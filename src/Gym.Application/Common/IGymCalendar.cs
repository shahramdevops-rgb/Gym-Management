namespace Gym.Application.Common;

/// <summary>
/// "Today" as the gym sees it: the current date in <c>Gym:TimeZone</c> (BUSINESS_RULES.md §0).
/// </summary>
/// <remarks>
/// The one place that turns the clock into a business date. Every rule that depends on the day
/// (is this subscription expired, where does a new one start) takes the result as a
/// <see cref="DateOnly"/>, so they all agree on when midnight is.
/// </remarks>
public interface IGymCalendar
{
    DateOnly Today();

    /// <summary>
    /// The time of day now in <c>Gym:TimeZone</c>: what the SMS runs check against their sending
    /// hours, 08:00–22:00 (BUSINESS_RULES.md §10).
    /// </summary>
    TimeOnly TimeOfDay();

    /// <summary>
    /// The gym's wall clock now, in <c>Gym:TimeZone</c>: the date and the time of day from one
    /// reading, so a rule that needs both (the last entry of the day, BUSINESS_RULES.md §7) cannot
    /// see Saturday's date with Sunday's time at midnight.
    /// </summary>
    DateTime Now();

    /// <summary>
    /// Midnight of <paramref name="date"/> in <c>Gym:TimeZone</c>, as a UTC moment. Turns a
    /// business date range into a moment range, for filtering a <c>timestamptz</c> column such as
    /// <c>Attendance.CheckedInAt</c> by day.
    /// </summary>
    DateTimeOffset StartOfDayUtc(DateOnly date);

    /// <summary>
    /// <c>Gym:TimeZone</c> itself, for the one caller that needs the zone rather than a moment or
    /// a date in it: the nightly job's own recurring-job schedule (Gym.Infrastructure/Jobs), so
    /// <c>Gym:ClosingTime</c> fires at that local time regardless of the server's own clock.
    /// </summary>
    TimeZoneInfo TimeZone { get; }
}
