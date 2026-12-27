namespace Gym.Application.Subscriptions.CancelSubscription;

/// <param name="Reason">Why it is cancelled; its money's rows carry it too (BUSINESS_RULES.md §4 <i>Cancel</i>).</param>
/// <param name="NeverReceived">
/// The Owner says that what the desk entered as taken for it never came (BUSINESS_RULES.md §18): that money
/// comes off the money received and does not go on the wallet. Refused from Staff.
/// </param>
public sealed record CancelSubscriptionCommand(string Reason, bool NeverReceived = false);
