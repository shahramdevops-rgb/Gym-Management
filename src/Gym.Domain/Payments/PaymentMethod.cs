namespace Gym.Domain.Payments;

/// <summary>How a payment was received (BUSINESS_RULES.md §0, decided with the developer in task 4.4).</summary>
public enum PaymentMethod
{
    Cash,
    Card,
    BankTransfer,

    /// <summary>
    /// کیف پول: the money was already with the gym, on the member's wallet (BUSINESS_RULES.md §18).
    /// It pays for an item and brings nothing in, so no figure of money received may count it (the
    /// figures learn that in task 18.2, before anything can write one).
    /// </summary>
    Wallet,
}
