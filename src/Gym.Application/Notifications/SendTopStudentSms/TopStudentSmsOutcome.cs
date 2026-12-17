namespace Gym.Application.Notifications.SendTopStudentSms;

/// <summary>What became of one SMS job for a month's first student, for the log and the tests.</summary>
public enum TopStudentSmsOutcome
{
    Sent,

    /// <summary>Refused, the credit used up, or every try used: the Owner can resend it.</summary>
    Failed,

    /// <summary>The request left and no answer came: it may have arrived.</summary>
    Unknown,

    /// <summary>A job stopped mid-send left the row <c>Pending</c>; it is now <c>Unknown</c>.</summary>
    Interrupted,

    /// <summary>The member already had this month's SMS from this trainer.</summary>
    AlreadyWritten,

    /// <summary>All SMS or this kind has been turned off since the announcement.</summary>
    Off,

    /// <summary>Outside 08:00–22:00: put off until 10:00.</summary>
    Deferred,

    /// <summary>The place is gone or not a first one, or the member was deactivated, before the SMS went.</summary>
    NoLongerDue,
}
