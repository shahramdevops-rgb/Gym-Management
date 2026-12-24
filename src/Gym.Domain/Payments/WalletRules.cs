using Gym.Domain.ServiceCharges;

namespace Gym.Domain.Payments;

/// <summary>What a member's wallet may be spent on (BUSINESS_RULES.md §18 <i>Paying from it</i>).</summary>
public static class WalletRules
{
    /// <summary>
    /// The gym's own things: plans, single visits, هوازی and the cafe. Not the sales at the desk
    /// (فروشگاه, آنالیز and متفرقه): that money is someone else's, and the gym already counted the
    /// charge as its own.
    /// </summary>
    /// <param name="target">What is being paid for.</param>
    /// <param name="serviceKind">A service charge's kind; <c>null</c> for anything else.</param>
    public static bool CanPayFor(PaymentTargetKind target, ServiceChargeKind? serviceKind) => target switch
    {
        PaymentTargetKind.Subscription or PaymentTargetKind.CafeOrder => true,
        PaymentTargetKind.ServiceCharge => serviceKind is { } kind && !ServiceCharge.IsSaleKind(kind),
        PaymentTargetKind.Wallet => false,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown payment target kind."),
    };
}
