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
}
