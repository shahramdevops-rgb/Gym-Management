namespace Gym.Application.OnlinePayments.BuyPlanFromWallet;

/// <param name="SessionCount">5 to 30 (BUSINESS_RULES.md §3); the days follow from it.</param>
/// <param name="Amount">The price the member said yes to. The server works it out again and sells at no other.</param>
/// <param name="StartDate">
/// The first day they said yes to. Once this plan is written the next one starts later, so the same
/// request sent twice names a day that is taken: the plan already bought, not a second one.
/// </param>
/// <param name="IsRepeat">
/// The app says that it sent this one before and never heard the answer. Only then is a plan the gym has
/// cancelled since the answer too: its day is free again, and nothing else tells the repeat of a purchase
/// from a new one like it.
/// </param>
/// <param name="DiscountCode">
/// As the member typed it; <c>null</c> without one (§3 <i>Discount codes</i>). Already taken off
/// <paramref name="Amount"/>.
/// </param>
public sealed record BuyPlanFromWalletCommand(
    int SessionCount, decimal Amount, DateOnly StartDate, bool IsRepeat = false, string? DiscountCode = null);
