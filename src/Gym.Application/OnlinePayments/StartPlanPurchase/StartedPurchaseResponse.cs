namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <param name="Id">The purchase, for asking later what became of it.</param>
/// <param name="PayUrl">Where the app sends the member's browser to pay, as it stands.</param>
/// <param name="Amount">What the member pays, in Toman, fixed from now on.</param>
public sealed record StartedPurchaseResponse(Guid Id, string PayUrl, decimal Amount);
