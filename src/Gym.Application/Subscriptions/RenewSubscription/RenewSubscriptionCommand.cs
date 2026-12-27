namespace Gym.Application.Subscriptions.RenewSubscription;

/// <summary>
/// The renewal's own numbers come from the member's latest plan. What the desk adds is a discount code, and
/// whether the member's wallet pays.
/// </summary>
/// <param name="DiscountCode">As it was typed; <c>null</c> without one (BUSINESS_RULES.md §3 <i>Discount codes</i>).</param>
/// <param name="SessionCount">
/// The sessions of the plan the desk read on the screen. Renewing sells the latest plan, and another may
/// have been bought since the page was opened: then nothing is sold. <c>null</c> from a page that does not
/// say.
/// </param>
/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time, as for a plan sold any other way (§18 <i>By
/// itself</i>).
/// </param>
public sealed record RenewSubscriptionCommand(string? DiscountCode = null, int? SessionCount = null, bool LeaveWallet = false);
