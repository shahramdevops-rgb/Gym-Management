namespace Gym.Application.Common;

/// <summary>Whether members may buy online (BUSINESS_RULES.md §17, roadmap 17.5).</summary>
public interface IOnlinePaymentPolicy
{
    /// <summary>
    /// <c>OnlinePayments:Enabled</c>. Closing stops new purchases only: one already at the bank is
    /// still settled, because its money may have moved.
    /// </summary>
    bool IsOpen { get; }
}
