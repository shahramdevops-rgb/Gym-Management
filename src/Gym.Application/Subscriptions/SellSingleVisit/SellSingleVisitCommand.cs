namespace Gym.Application.Subscriptions.SellSingleVisit;

/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time, as for a plan (BUSINESS_RULES.md §18
/// <i>By itself</i>).
/// </param>
public sealed record SellSingleVisitCommand(bool LeaveWallet = false);
