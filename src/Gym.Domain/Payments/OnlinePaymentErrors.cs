using Gym.Domain.Common;

namespace Gym.Domain.Payments;

public static class OnlinePaymentErrors
{
    /// <summary>Buying online is closed by a setting until everything outside the code is ready (§17, roadmap 17.5).</summary>
    public static readonly Error Closed = Error.BusinessRule(
        "OnlinePayments.Closed",
        "Buying online is not open.");

    /// <summary>
    /// §17 <i>What is sold, to whom</i>: at most <see cref="OnlinePayment.MaxWaitingPlans"/> plans waiting
    /// to start. The desk may still sell one.
    /// </summary>
    public static readonly Error TooManyPlansWaiting = Error.BusinessRule(
        "OnlinePayments.TooManyPlansWaiting",
        "The member has as many plans waiting to start as can be bought online, so another cannot be until one of them starts.");

    /// <summary>
    /// §17 <i>The payment</i>: another plan of the member's was recorded after this payment started, so
    /// this one was most likely paid by mistake. Its money goes back.
    /// </summary>
    public static readonly Error PlanRecordedMeanwhile = Error.BusinessRule(
        "OnlinePayments.PlanRecordedMeanwhile",
        "Another plan was recorded for this member after this payment started, so the payment was not accepted.");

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

    /// <summary>§17 <i>Paying a debt</i>: the gateway is closed, as for a plan. The desk takes the money meanwhile.</summary>
    public static readonly Error DebtClosed = Error.BusinessRule(
        "OnlinePayments.DebtClosed",
        "Paying a debt online is not open.");

    /// <summary>
    /// §17 <i>Paying a debt</i>: فروشگاه, آنالیز and متفرقه are someone else's money, so neither the gateway
    /// nor a wallet pays them.
    /// </summary>
    public static readonly Error DebtOnlyAtTheDesk = Error.BusinessRule(
        "OnlinePayments.DebtOnlyAtTheDesk",
        "One of these items is paid at the desk only.");

    /// <summary>
    /// The bank, asked as the member started to pay a debt, said an earlier payment of theirs was paid. What
    /// it was for is no longer owed, so what is left has to be read again.
    /// </summary>
    public static readonly Error EarlierDebtPaymentRecorded = Error.BusinessRule(
        "OnlinePayments.EarlierDebtPaymentRecorded",
        "An earlier online payment of this member's debt was found paid and has just been recorded, so another was not started.");

    /// <summary>
    /// An earlier payment of a debt was paid and accepted, and the bank's last word on it has not been heard.
    /// Another one now could take the money for the same thing twice.
    /// </summary>
    public static readonly Error EarlierDebtPaymentUnsettled = Error.BusinessRule(
        "OnlinePayments.EarlierDebtPaymentUnsettled",
        "An earlier online payment of this member's debt is still being verified, so another cannot be started.");

    /// <summary>
    /// What the member read before saying yes is no longer so: the Owner changed the price, or another
    /// plan of theirs moved the first day. Nothing is sold at other numbers than the ones they saw (§18).
    /// </summary>
    public static readonly Error OfferChanged = Error.Conflict(
        "OnlinePayments.OfferChanged",
        "The price or the first day of this plan changed since it was shown; nothing was sold.");

    /// <summary>
    /// A purchase from the wallet whose answer was lost, asked about again after the gym cancelled its plan
    /// (§18 <i>In the app</i>). The money is back on the wallet; buying it again is for the member to say.
    /// </summary>
    public static readonly Error BoughtPlanCancelled = Error.BusinessRule(
        "OnlinePayments.BoughtPlanCancelled",
        "This purchase was recorded and its plan has been cancelled since, so it was not bought again.");

    /// <summary>The gateway takes whole Rials between its own two limits.</summary>
    public static readonly Error AmountNotPayable = Error.BusinessRule(
        "OnlinePayments.AmountNotPayable",
        "The gateway cannot take this amount.");

    /// <summary>The gateway did not answer or refused to start the payment. Nothing was paid.</summary>
    public static readonly Error GatewayUnavailable = Error.BusinessRule(
        "OnlinePayments.GatewayUnavailable",
        "The payment gateway could not start the payment.");

    /// <summary>The transfer is recorded once and not changed afterwards.</summary>
    public static readonly Error RefundAlreadySent = Error.BusinessRule(
        "OnlinePayments.RefundAlreadySent",
        "The transfer of this refund is already recorded.");

    public static readonly Error RefundTrackingNumberRequired = Error.Validation(
        "OnlinePayments.RefundTrackingNumberRequired",
        "The transfer's tracking number is required.");

    public static readonly Error RefundTrackingNumberTooLong = Error.Validation(
        "OnlinePayments.RefundTrackingNumberTooLong",
        "The transfer's tracking number is too long.");

    /// <summary>Two people recorded the same transfer at the same moment; the second is refused.</summary>
    public static readonly Error ChangedConcurrently = Error.Conflict(
        "OnlinePayments.ChangedConcurrently",
        "It was changed by someone else at the same moment. Reload and try again.");

    public static readonly Error NotFound = Error.NotFound(
        "OnlinePayments.NotFound",
        "Online payment not found.");

    /// <summary>§17 <i>Cancelling and giving the money back</i>: there is one only once something was cancelled.</summary>
    public static readonly Error RefundNotFound = Error.NotFound(
        "OnlinePayments.RefundNotFound",
        "There is no such online refund to send back.");
}
