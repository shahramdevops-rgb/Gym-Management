using System.Text.Json.Serialization;

using Gym.Application.Subscriptions;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

namespace Gym.Application.Payments;

/// <summary>One handover of money whose payments still stand (BUSINESS_RULES.md §18, <see cref="Handovers"/>).</summary>
/// <param name="Amount">All of it: the sum of the items.</param>
/// <param name="Items">What it had paid, one or more, each owed again once it is undone.</param>
/// <param name="AlreadyOnWallet">
/// The part of the same «تسویه یکجا» whose item was cancelled before: that money went on the member's wallet
/// and is not undone with the rest, so the Owner takes it off there.
/// </param>
public sealed record HandoverResponse(decimal Amount, IReadOnlyList<HandoverItemResponse> Items, decimal AlreadyOnWallet);

/// <summary>
/// One payment of a handover that would be undone with the others (BUSINESS_RULES.md §18), labelled as a row
/// of a payment history is.
/// </summary>
/// <param name="SubscriptionPlan">What a plan sold; <c>null</c> unless a plan.</param>
/// <param name="ServiceKind"><c>null</c> unless a service charge.</param>
/// <param name="ServiceDescription">What a sale (فروشگاه, آنالیز) sold; <c>null</c> for anything else.</param>
/// <param name="Amount">What it paid, which would be owed again.</param>
public sealed record HandoverItemResponse(
    Guid PaymentId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentTargetKind>))] PaymentTargetKind TargetKind,
    PlanSummary? SubscriptionPlan,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ServiceChargeKind>))] ServiceChargeKind? ServiceKind,
    string? ServiceDescription,
    decimal Amount);
