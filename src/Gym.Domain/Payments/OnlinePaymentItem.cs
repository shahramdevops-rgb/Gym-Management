using Gym.Domain.Common;

namespace Gym.Domain.Payments;

/// <summary>
/// One thing a member ticked to pay at the gateway (BUSINESS_RULES.md §17 <i>Paying a debt</i>), with
/// what they read as still owed on it. Made with its <see cref="OnlinePayment"/> and never changed: before
/// the gym takes the money it asks whether exactly this is still owed.
/// </summary>
public sealed class OnlinePaymentItem : Entity
{
    // For EF Core.
    private OnlinePaymentItem()
    {
    }

    public Guid OnlinePaymentId { get; private set; }

    public Guid? SubscriptionId { get; private set; }

    public Guid? ServiceChargeId { get; private set; }

    public Guid? CafeOrderId { get; private set; }

    /// <summary>All that was owed on it as the payment started: an item is paid whole online.</summary>
    public decimal Amount { get; private set; }

    public PaymentTargetKind Kind =>
        SubscriptionId is not null ? PaymentTargetKind.Subscription
        : ServiceChargeId is not null ? PaymentTargetKind.ServiceCharge
        : PaymentTargetKind.CafeOrder;

    /// <summary>The subscription's, service charge's or cafe order's id.</summary>
    public Guid ItemId => SubscriptionId ?? ServiceChargeId ?? CafeOrderId!.Value;

    /// <summary>Only <see cref="OnlinePayment.StartDebt"/> makes one, from the member's debt.</summary>
    internal static OnlinePaymentItem Of(Guid onlinePaymentId, SettlementItem owed) => new()
    {
        OnlinePaymentId = onlinePaymentId,
        SubscriptionId = owed.Kind == PaymentTargetKind.Subscription ? owed.Id : null,
        ServiceChargeId = owed.Kind == PaymentTargetKind.ServiceCharge ? owed.Id : null,
        CafeOrderId = owed.Kind == PaymentTargetKind.CafeOrder ? owed.Id : null,
        Amount = owed.Outstanding,
    };
}
