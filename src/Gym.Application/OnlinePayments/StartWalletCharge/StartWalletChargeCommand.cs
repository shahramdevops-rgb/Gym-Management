namespace Gym.Application.OnlinePayments.StartWalletCharge;

/// <param name="Amount">In Toman, between the Owner's limits (BUSINESS_RULES.md §18 <i>The limits</i>).</param>
public sealed record StartWalletChargeCommand(decimal Amount);
