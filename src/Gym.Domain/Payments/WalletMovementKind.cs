namespace Gym.Domain.Payments;

/// <summary>
/// The four things that move a member's wallet (BUSINESS_RULES.md §18). Not stored: a payment's
/// <see cref="Payment.Kind"/> and whether its method is the wallet say which one it is (ADR 0013).
/// </summary>
public enum WalletMovementKind
{
    /// <summary>شارژ: money put on it.</summary>
    Charge,

    /// <summary>پس دادن موجودی: money given back to the member from it.</summary>
    Withdrawal,

    /// <summary>Something paid from it.</summary>
    Spent,

    /// <summary>What was paid from it, returned because the item was cancelled or voided.</summary>
    Returned,
}
