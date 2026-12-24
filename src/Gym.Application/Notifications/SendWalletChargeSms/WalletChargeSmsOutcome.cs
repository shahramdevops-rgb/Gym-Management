namespace Gym.Application.Notifications.SendWalletChargeSms;

/// <summary>What became of one job for a wallet's charge, for the log and the tests.</summary>
public enum WalletChargeSmsOutcome
{
    Sent,

    /// <summary>Refused, the credit used up, or every try used: the Owner can resend it.</summary>
    Failed,

    /// <summary>The request left and no answer came: it may have arrived.</summary>
    Unknown,

    /// <summary>A job stopped mid-send left the row <c>Pending</c>; it is now <c>Unknown</c>.</summary>
    Interrupted,

    /// <summary>The charge already has its SMS.</summary>
    AlreadyWritten,

    /// <summary>All SMS or this kind has been turned off since the charge.</summary>
    Off,

    /// <summary>Outside 08:00–22:00: put off until 10:00.</summary>
    Deferred,

    /// <summary>The member has been deactivated since the charge.</summary>
    NoLongerDue,
}
