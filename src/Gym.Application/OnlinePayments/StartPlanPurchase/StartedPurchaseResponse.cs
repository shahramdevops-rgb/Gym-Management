namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <param name="Id">The purchase, for asking later what became of it.</param>
/// <param name="PayUrl">Where the app sends the member's browser to pay, as it stands.</param>
/// <param name="Amount">What the member pays, in Toman, fixed from now on.</param>
/// <param name="StartDate">
/// The first day of the plan if it is paid today. Both are for the page to compare with what it showed:
/// the member is not sent to pay for something else.
/// </param>
public sealed record StartedPurchaseResponse(Guid Id, string PayUrl, decimal Amount, DateOnly StartDate);
