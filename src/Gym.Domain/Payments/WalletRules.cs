using Gym.Domain.ServiceCharges;

namespace Gym.Domain.Payments;

/// <summary>What a member's wallet may be spent on, and what each of its rows is (BUSINESS_RULES.md §18).</summary>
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

    /// <summary>
    /// Which of the four movements a wallet's row is (ADR 0013). Money from outside comes in as a
    /// payment and leaves as a refund; the method Wallet is the other side of the same wallet, so a
    /// payment by it spends and its refund returns.
    /// </summary>
    public static WalletMovementKind MovementOf(PaymentKind kind, PaymentMethod method) =>
        (kind, method == PaymentMethod.Wallet) switch
        {
            (PaymentKind.Payment, false) => WalletMovementKind.Charge,
            (PaymentKind.Refund, false) => WalletMovementKind.Withdrawal,
            (PaymentKind.Payment, true) => WalletMovementKind.Spent,
            (PaymentKind.Refund, true) => WalletMovementKind.Returned,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown payment kind."),
        };

    /// <summary>Whether a movement adds to the balance; every other one takes off it.</summary>
    public static bool Adds(WalletMovementKind movement) =>
        movement is WalletMovementKind.Charge or WalletMovementKind.Returned;
}
