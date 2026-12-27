namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <param name="SessionCount">5 to 30 (BUSINESS_RULES.md §3); the days and the price follow from it.</param>
/// <param name="DiscountCode">As the member typed it; <c>null</c> without one (§3 <i>Discount codes</i>).</param>
public sealed record StartPlanPurchaseCommand(int SessionCount, string? DiscountCode = null);
