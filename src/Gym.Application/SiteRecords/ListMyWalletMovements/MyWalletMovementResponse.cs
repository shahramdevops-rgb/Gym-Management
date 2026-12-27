using System.Text.Json.Serialization;

using Gym.Application.Subscriptions;
using Gym.Application.Wallets.ListWalletMovements;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

namespace Gym.Application.SiteRecords.ListMyWalletMovements;

/// <summary>
/// One movement of the member's own wallet and what was left after it (BUSINESS_RULES.md §18): the
/// panel's <see cref="WalletMovementResponse"/> without who took or gave the money and the reason they
/// wrote, which are the staff's (§15 <i>The member's own records</i>).
/// </summary>
/// <param name="Amount">Always positive; <paramref name="Kind"/> says which way it went.</param>
/// <param name="TargetKind">What was paid for, or whose money came back; the wallet itself for a charge and a giving back.</param>
/// <param name="SubscriptionPlan">What a plan sold; <c>null</c> unless a plan.</param>
/// <param name="ServiceKind"><c>null</c> unless a service charge.</param>
/// <param name="Method">How a charge came in or a giving back left; the wallet for everything on an item.</param>
/// <param name="ReferenceNumber">The card reader's or the transfer's reference, which the member may hold a receipt for.</param>
public sealed record MyWalletMovementResponse(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter<WalletMovementKind>))] WalletMovementKind Kind,
    decimal Amount,
    decimal BalanceAfter,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentTargetKind>))] PaymentTargetKind TargetKind,
    PlanSummary? SubscriptionPlan,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ServiceChargeKind>))] ServiceChargeKind? ServiceKind,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber,
    DateTimeOffset PaidAt)
{
    public static MyWalletMovementResponse From(WalletMovementResponse movement)
    {
        ArgumentNullException.ThrowIfNull(movement);

        return new MyWalletMovementResponse(
            movement.Id,
            movement.Kind,
            movement.Amount,
            movement.BalanceAfter,
            movement.TargetKind,
            movement.SubscriptionPlan,
            movement.ServiceKind,
            movement.Method,
            movement.ReferenceNumber,
            movement.PaidAt);
    }
}
