using Gym.Domain.Common;

namespace Gym.Domain.Attendances;

/// <summary>Setting the last entry of each day (BUSINESS_RULES.md §7 <i>Last entry</i>).</summary>
public static class LastEntryErrors
{
    public static readonly Error TimeOutOfRange = Error.Validation(
        "LastEntry.TimeOutOfRange",
        "The last entry time must be between 12:00 and 22:55.");

    public static readonly Error TimeNotOnStep = Error.Validation(
        "LastEntry.TimeNotOnStep",
        $"The last entry time must be on a {LastEntrySchedule.MinuteStep}-minute step.");

    /// <summary>Two people saved the times at the same moment; the second save is refused.</summary>
    public static readonly Error ChangedConcurrently = Error.Conflict(
        "LastEntry.ChangedConcurrently",
        "The last entry times were changed by someone else at the same moment. Reload and try again.");
}
