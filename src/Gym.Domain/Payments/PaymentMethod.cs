namespace Gym.Domain.Payments;

/// <summary>How a payment was received (BUSINESS_RULES.md §0, decided with the developer in task 4.4).</summary>
public enum PaymentMethod
{
    Cash,
    Card,
    BankTransfer,

    /// <summary>
    /// درگاه: a member paid online for their own plan (BUSINESS_RULES.md §17). Only a payment verified
    /// with the gateway is written so; the desk never chooses it.
    /// </summary>
    Online,

    /// <summary>
    /// کیف پول: the money was already with the gym, on the member's wallet (BUSINESS_RULES.md §18).
    /// It pays for an item and brings nothing in: a figure of what is paid of a sale counts it, and a
    /// figure of money received never does (§18 <i>In the reports</i>).
    /// </summary>
    Wallet,
}
