namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <param name="SessionCount">5 to 30 (BUSINESS_RULES.md §3); the days and the price follow from it.</param>
public sealed record StartPlanPurchaseCommand(int SessionCount);
