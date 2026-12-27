namespace Gym.Application.Subscriptions.RenewSubscription;

/// <summary>The renewal's own numbers come from the member's latest plan; nothing of it is typed but the code.</summary>
/// <param name="DiscountCode">As it was typed; <c>null</c> without one (BUSINESS_RULES.md §3 <i>Discount codes</i>).</param>
/// <param name="SessionCount">
/// The sessions of the plan the desk read on the screen. Renewing sells the latest plan, and another may
/// have been bought since the page was opened: then nothing is sold. <c>null</c> from a page that does not
/// say.
/// </param>
public sealed record RenewSubscriptionCommand(string? DiscountCode = null, int? SessionCount = null);
