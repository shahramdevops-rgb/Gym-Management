namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <param name="Id">The purchase, for asking later what became of it.</param>
/// <param name="Authority">The gateway's name for the payment: the pay page sends the member to the bank with it.</param>
/// <param name="Amount">What the member pays, in Toman, fixed from now on.</param>
public sealed record StartedPurchaseResponse(Guid Id, string Authority, decimal Amount);
