using Gym.Domain.Common;

namespace Gym.Domain.Payments;

public static class PaymentErrors
{
    public static readonly Error AmountNotPositive = Error.Validation(
        "Payments.AmountNotPositive",
        "Payment amount must be greater than zero.");

    public static readonly Error AmountTooLarge = Error.Validation(
        "Payments.AmountTooLarge",
        "Payment amount is too large.");

    public static readonly Error AmountTooManyDecimals = Error.Validation(
        "Payments.AmountTooManyDecimals",
        $"Payment amount can have at most {Payment.AmountDecimals} decimal places.");

    public static readonly Error ReferenceNumberTooLong = Error.Validation(
        "Payments.ReferenceNumberTooLong",
        "Reference number is too long.");

    public static readonly Error MethodInvalid = Error.Validation(
        "Payments.MethodInvalid",
        "Payment method is not valid.");

    /// <summary>BUSINESS_RULES.md §5: a subscription, and likewise a service charge, cannot be overpaid.</summary>
    public static readonly Error Overpayment = Error.BusinessRule(
        "Payments.Overpayment",
        "This payment would exceed what is owed on the item.");

    public static readonly Error RefundReasonRequired = Error.Validation(
        "Payments.RefundReasonRequired",
        "A reason is required to refund a payment.");

    public static readonly Error RefundReasonTooLong = Error.Validation(
        "Payments.RefundReasonTooLong",
        "The refund reason is too long.");

    public static readonly Error NotFound = Error.NotFound(
        "Payments.NotFound",
        "Payment not found.");

    /// <summary>What the desk is about to cancel, asked about before the question, is not there.</summary>
    public static readonly Error TargetNotFound = Error.NotFound(
        "Payments.TargetNotFound",
        "There is no such plan, service charge or cafe order.");

    // ---- «این پول دریافت نشده بود» (BUSINESS_RULES.md §18) ----

    /// <summary>
    /// Only money the desk said it took for a member's item can turn out never to have come. The bank has
    /// confirmed what came by the gateway, a payment from the wallet came off a real balance, and what a
    /// guest or a walk-in then owed would be owed by nobody: theirs is cancelled instead.
    /// </summary>
    public static readonly Error CannotBeUndone = Error.BusinessRule(
        "Payments.CannotBeUndone",
        "Only money taken at the desk for something of a member's can be marked as never received.");

    /// <summary>It was undone already, or what it paid for was cancelled since and its money is on the wallet.</summary>
    public static readonly Error NoLongerStands = Error.Conflict(
        "Payments.NoLongerStands",
        "This payment was undone already, or what it paid for has been cancelled since.");

    /// <summary>
    /// What the Owner read as never received is not what stands now: a payment was entered, or something it
    /// had paid for was cancelled, since the form was opened. Undoing it unread could take off money that came.
    /// </summary>
    public static readonly Error HandoverChanged = Error.Conflict(
        "Payments.HandoverChanged",
        "The money to undo has changed since it was shown.");

    /// <summary>
    /// Staff cancel a هوازی and a cafe order, but only the Owner says that its money never came: otherwise
    /// someone could take the money and say so.
    /// </summary>
    public static readonly Error OnlyTheOwnerUndoes = Error.Forbidden(
        "Payments.OnlyTheOwnerUndoes",
        "Only the Owner can mark money as never received.");

    /// <summary>
    /// BUSINESS_RULES.md §12 <i>History</i>: Staff read payments of today and the
    /// <see cref="PaymentHistoryWindow.StaffDaysBeforeToday"/> days before it, and nothing earlier.
    /// </summary>
    public static readonly Error HistoryTooFarBack = Error.Forbidden(
        "Payments.HistoryTooFarBack",
        "Staff can see payments of today and the 3 days before it only.");

    public static readonly Error InvalidDateRange = Error.Validation(
        "Payments.InvalidDateRange",
        "'from' must not be after 'to'.");

    public static readonly Error InvalidSource = Error.Validation(
        "Payments.InvalidSource",
        "Payment source is not valid.");

    /// <summary>The sales history's «پرداخت شده / پرداخت نشده» choice named neither (§12 <i>Sales in the history</i>).</summary>
    public static readonly Error InvalidPaidFilter = Error.Validation(
        "Payments.InvalidPaidFilter",
        "Paid filter is not valid.");
}
