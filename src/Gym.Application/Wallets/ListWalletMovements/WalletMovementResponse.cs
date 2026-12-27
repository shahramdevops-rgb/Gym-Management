using System.Text.Json.Serialization;

using Gym.Application.Subscriptions;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

namespace Gym.Application.Wallets.ListWalletMovements;

/// <summary>One movement of a member's wallet, and what was left on it (BUSINESS_RULES.md §18).</summary>
/// <param name="Id">The payment that is this movement (ADR 0013).</param>
/// <param name="Amount">Always positive; <paramref name="Kind"/> says which way it went.</param>
/// <param name="BalanceAfter">What the wallet held once this movement was counted.</param>
/// <param name="TargetKind">What was paid for, or whose money came back; the wallet itself for a charge and a withdrawal.</param>
/// <param name="TargetId">The plan, هوازی or cafe order; the member for a charge and a withdrawal.</param>
/// <param name="SubscriptionPlan">What the subscription sold, which the frontend labels; <c>null</c> unless a subscription.</param>
/// <param name="ServiceKind"><c>null</c> unless a service charge.</param>
/// <param name="Method">How a charge came in or a withdrawal left; the wallet for everything on an item.</param>
/// <param name="ArrivedBy">
/// On money returned by a cancel, how it had been paid; <c>null</c> when that was from this wallet, and on every other movement.
/// </param>
/// <param name="ReceivedByUserId">Who took or gave the money; <c>null</c> when nobody at the desk did, as for a payment made online.</param>
/// <param name="Reason">Why the money went back; <c>null</c> for a charge and a payment.</param>
public sealed record WalletMovementResponse(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter<WalletMovementKind>))] WalletMovementKind Kind,
    decimal Amount,
    decimal BalanceAfter,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentTargetKind>))] PaymentTargetKind TargetKind,
    Guid TargetId,
    PlanSummary? SubscriptionPlan,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ServiceChargeKind>))] ServiceChargeKind? ServiceKind,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod? ArrivedBy,
    string? ReferenceNumber,
    DateTimeOffset PaidAt,
    Guid? ReceivedByUserId,
    string? Reason);
