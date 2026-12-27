namespace Gym.Application.OnlinePayments.StartDebtPayment;

/// <summary>A payment is open at the gateway; the debt is as it was until it is paid and verified.</summary>
/// <param name="Id">The purchase's id, which its result page asks about (<c>GetMyPurchase</c>).</param>
/// <param name="PayUrl">Where the member's browser goes to pay.</param>
public sealed record StartedDebtPaymentResponse(Guid Id, string PayUrl, decimal Amount);
