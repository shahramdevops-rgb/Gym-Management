namespace Gym.Domain.Bookings;

/// <summary>Where a <see cref="ScheduleRequest"/> stands (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>). Stored as its name.</summary>
public enum ScheduleRequestStatus
{
    /// <summary>Waiting for the trainer. A link has one at most.</summary>
    Waiting = 1,

    /// <summary>The trainer confirmed it: it is now the student's fixed program.</summary>
    Accepted = 2,

    /// <summary>The trainer declined it; the student reads it and may pick again.</summary>
    Declined = 3,

    /// <summary>The student took it back («لغو درخواست»).</summary>
    Cancelled = 4,

    /// <summary>The student sent another pick while it waited.</summary>
    Replaced = 5,

    /// <summary>The trainer saved the student's program themselves while it waited.</summary>
    Superseded = 6,

    /// <summary>The trainer took the permission back while it waited.</summary>
    PermissionStopped = 7,

    /// <summary>The coaching ended while it waited, however it ended.</summary>
    LinkEnded = 8,
}
