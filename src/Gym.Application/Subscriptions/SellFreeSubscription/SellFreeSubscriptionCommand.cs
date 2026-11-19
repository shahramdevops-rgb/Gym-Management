namespace Gym.Application.Subscriptions.SellFreeSubscription;

/// <summary>
/// A plan the Owner gives a member for free (BUSINESS_RULES.md §4 <i>Free plan</i>, task 6.5.39): its
/// sessions, as any plan, and why it is free. No days and no price: the days follow from the
/// sessions (§3) and the price is 0.
/// </summary>
public sealed record SellFreeSubscriptionCommand(int SessionCount, string Reason);
