namespace Gym.Application.Subscriptions.RenewSubscription;

/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time, as for a plan sold any other way
/// (BUSINESS_RULES.md §18 <i>By itself</i>).
/// </param>
public sealed record RenewSubscriptionCommand(bool LeaveWallet = false);
