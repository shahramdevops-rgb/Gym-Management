namespace Gym.Domain.Payments;

/// <summary>What a member pays for at the gateway (BUSINESS_RULES.md §17, §18).</summary>
public enum OnlinePaymentPurpose
{
    /// <summary>A plan of their own, which exists only once it is paid.</summary>
    Plan,

    /// <summary>Money on their own wallet.</summary>
    WalletCharge,

    /// <summary>Things the gym has recorded for them already and they still owe, each paid whole.</summary>
    Debt,
}
