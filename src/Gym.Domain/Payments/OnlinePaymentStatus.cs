namespace Gym.Domain.Payments;

/// <summary>What has become of one attempt to pay online (BUSINESS_RULES.md §17 <i>The payment</i>).</summary>
public enum OnlinePaymentStatus
{
    /// <summary>Started, and not known yet: the member is at the bank, or never came back.</summary>
    Open,

    /// <summary>The gateway verified the money, and the plan and its payment are written. Final.</summary>
    Paid,

    /// <summary>
    /// No money came: cancelled, refused by the bank, never finished, or never started. Not final on
    /// its own: at the bank a member may try again on the same page, and money that did come is
    /// always recorded.
    /// </summary>
    Failed,

    /// <summary>
    /// The member paid, but the plan can no longer be sold to them, so the gym did not verify the
    /// payment and the gateway gives the money back by itself.
    /// </summary>
    NotAccepted,
}
