using System.Text.Json.Serialization;

using Gym.Domain.Payables;
using Gym.Domain.Payments;

namespace Gym.Application.Reports.GetNeedsAttention;

/// <summary>
/// The members the Owner should call today (BUSINESS_RULES.md §12 <i>Needs attention</i>). Each
/// list is its own question; one member can be on more than one.
/// </summary>
/// <param name="RunningOut">Plans running out with nothing bought after them, the soonest end first.</param>
/// <param name="Left">Members whose last plan ended in the last 30 days, the latest first.</param>
/// <param name="Absent">Members with a live plan who stopped coming, the longest away first.</param>
/// <param name="OldDebts">Members owing on sales more than 30 days old, the largest first.</param>
/// <param name="OldDebtWithoutMember">
/// What walk-ins at the cafe and guests owe on sales more than 30 days old: there is nobody to list.
/// </param>
/// <param name="PayablesDue">
/// Pending cheques and instalments, dated within 7 days or already past their date, the earliest
/// first (§9 <i>Cheques and instalments</i>).
/// </param>
/// <param name="RefundsToSend">
/// Cancelled online plans whose money the Owner has not sent back to the member's card yet, the oldest
/// cancel first (§17 <i>Cancelling and giving the money back</i>).
/// </param>
/// <param name="SignInCodeLimitReached">
/// Today's 300 code SMS of the site's sign-in are used up, so nobody can get a code until tomorrow
/// (§15). With the gym's few hundred members it means an attack, not a busy day.
/// </param>
public sealed record NeedsAttentionResponse(
    DateOnly Today,
    IReadOnlyList<RunningOutResponse> RunningOut,
    IReadOnlyList<LeftResponse> Left,
    IReadOnlyList<AbsentResponse> Absent,
    IReadOnlyList<OldDebtResponse> OldDebts,
    decimal OldDebtWithoutMember,
    IReadOnlyList<PayableDueResponse> PayablesDue,
    IReadOnlyList<RefundToSendResponse> RefundsToSend,
    bool SignInCodeLimitReached);

/// <param name="SessionsLeft">Zero when every session is used and the plan has not reached its end date.</param>
public sealed record RunningOutResponse(
    Guid MemberId, string FullName, string PhoneNumber, int SessionsLeft, DateOnly EndDate);

/// <param name="EndedOn">The last day of the member's last plan.</param>
public sealed record LeftResponse(Guid MemberId, string FullName, string PhoneNumber, DateOnly EndedOn);

/// <param name="LastVisitOn">The day of the member's last visit; <c>null</c> if they never came.</param>
/// <param name="DaysAway">
/// Days since the last visit, or since the plan started when they have not come on this plan.
/// </param>
public sealed record AbsentResponse(
    Guid MemberId, string FullName, string PhoneNumber, DateOnly? LastVisitOn, int DaysAway);

/// <param name="Owed">What the member still owes on sales more than 30 days old.</param>
/// <param name="OldestSaleOn">The day the oldest of those sales was recorded.</param>
public sealed record OldDebtResponse(
    Guid MemberId, string FullName, string PhoneNumber, decimal Owed, DateOnly OldestSaleOn);

/// <param name="OnlineRefundId">What the transfer is recorded on.</param>
/// <param name="Source">What was cancelled: a plan or single visit, هوازی, or a cafe order.</param>
/// <param name="CardNumber">The card it was paid with, its middle hidden; <c>null</c> if the gateway gave none.</param>
/// <param name="ReferenceNumber">The bank's reference of the purchase, to find it in the gateway's own panel.</param>
/// <param name="CancelledOn">The gym's day it was cancelled on: the money is due back within 7 working days of it.</param>
/// <param name="DaysSince">Days since then, today being 0.</param>
public sealed record RefundToSendResponse(
    Guid OnlineRefundId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentTargetKind>))] PaymentTargetKind Source,
    Guid MemberId,
    string FullName,
    string PhoneNumber,
    decimal Amount,
    string? CardNumber,
    string? ReferenceNumber,
    DateOnly CancelledOn,
    int DaysSince);

/// <param name="DueDate">Before today means past its date and still not marked paid.</param>
/// <param name="InstallmentNumber">The n of «قسط n از N»; null on a cheque.</param>
/// <param name="InstallmentCount">The N of «قسط n از N»; null on a cheque.</param>
public sealed record PayableDueResponse(
    Guid PayableId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PayableKind>))] PayableKind Kind,
    string Payee,
    decimal Amount,
    DateOnly DueDate,
    string Description,
    int? InstallmentNumber,
    int? InstallmentCount);
