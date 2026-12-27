namespace Gym.Domain.Payments;

/// <summary>
/// Which of the things a payment can belong to (BUSINESS_RULES.md §5) an item is. Shared by the
/// member's debt breakdown and their payment history, so both lists label a row the same way.
/// A wallet is never owed, so <see cref="Wallet"/> is in the history only.
/// </summary>
public enum PaymentTargetKind
{
    Subscription,
    ServiceCharge,
    CafeOrder,

    /// <summary>No item: the member's wallet was charged, or its money given back (§18).</summary>
    Wallet,
}
