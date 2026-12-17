namespace Gym.Application.Notifications.SendScheduleRequestSms;

/// <summary>What became of one trainer's SMS job about a student's pick, for the log and the tests.</summary>
public enum ScheduleRequestSmsOutcome
{
    Sent,

    /// <summary>Refused, the credit used up, or every try used: the Owner can resend it.</summary>
    Failed,

    /// <summary>The request left and no answer came: it may have arrived.</summary>
    Unknown,

    /// <summary>A job stopped mid-send left the row <c>Pending</c>; it is now <c>Unknown</c>.</summary>
    Interrupted,

    /// <summary>The trainer already had an SMS about this student's pick today.</summary>
    AlreadyWritten,

    /// <summary>All SMS or this kind has been turned off since the pick.</summary>
    Off,

    /// <summary>Outside 08:00–22:00: put off until 10:00.</summary>
    Deferred,

    /// <summary>
    /// The pick is no longer waiting (confirmed, declined, taken back, replaced, closed), the trainer
    /// was stopped, or the member deactivated, before the SMS went.
    /// </summary>
    NoLongerDue,
}
