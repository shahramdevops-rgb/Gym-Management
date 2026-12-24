using Gym.Domain.Common;

namespace Gym.Domain.Payments;

public static class OnlinePaymentErrors
{
    /// <summary>Buying online is closed by a setting until everything outside the code is ready (§17, roadmap 17.5).</summary>
    public static readonly Error Closed = Error.BusinessRule(
        "OnlinePayments.Closed",
        "Buying online is not open.");

    /// <summary>§17 <i>What is sold, to whom</i>: one plan waiting at most. The desk may still sell one.</summary>
    public static readonly Error PlanAlreadyWaiting = Error.BusinessRule(
        "OnlinePayments.PlanAlreadyWaiting",
        "The member already has a plan that has not started, so another cannot be bought online.");

    /// <summary>§17 <i>What is sold, to whom</i>: a site user (§16) buys their first plan at the desk.</summary>
    public static readonly Error MembersOnly = Error.BusinessRule(
        "OnlinePayments.MembersOnly",
        "Only a member of the gym can buy a plan online; the first one is sold at the desk.");

    /// <summary>
    /// §17 <i>The payment</i>: an earlier purchase was paid and accepted, and the bank's last word on it
    /// has not been heard. Another one now could end in two plans.
    /// </summary>
    public static readonly Error EarlierPaymentUnsettled = Error.BusinessRule(
        "OnlinePayments.EarlierPaymentUnsettled",
        "An earlier online payment of this member is still being verified, so another cannot be started.");

    /// <summary>
    /// §17 <i>The payment</i>: the bank, asked as this purchase started, said an earlier one of the
    /// member's was paid. Its plan is written now, so this one would most likely be bought by mistake.
    /// </summary>
    public static readonly Error EarlierPaymentRecorded = Error.BusinessRule(
        "OnlinePayments.EarlierPaymentRecorded",
        "An earlier online payment of this member was found paid and its plan has just been recorded, so another was not started.");

    /// <summary>The gateway takes whole Rials between its own two limits.</summary>
    public static readonly Error AmountNotPayable = Error.BusinessRule(
        "OnlinePayments.AmountNotPayable",
        "The gateway cannot take this amount.");

    /// <summary>The gateway did not answer or refused to start the payment. Nothing was paid.</summary>
    public static readonly Error GatewayUnavailable = Error.BusinessRule(
        "OnlinePayments.GatewayUnavailable",
        "The payment gateway could not start the payment.");

    public static readonly Error NotFound = Error.NotFound(
        "OnlinePayments.NotFound",
        "Online payment not found.");
}
