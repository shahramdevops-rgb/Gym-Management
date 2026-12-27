namespace Gym.Application.Subscriptions.AssignSubscription;

/// <summary>
/// The plan the desk builds for the member (BUSINESS_RULES.md §3): only its sessions. No days and no
/// price: the server works both out from the sessions, so the desk never types either.
/// </summary>
/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time. Otherwise the plan comes off it by itself, as far
/// as it goes (§18 <i>By itself</i>).
/// </param>
public sealed record AssignSubscriptionCommand(int SessionCount, bool LeaveWallet = false);
