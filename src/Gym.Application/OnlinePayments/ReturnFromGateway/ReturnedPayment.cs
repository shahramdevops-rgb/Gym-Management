using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.ReturnFromGateway;

/// <summary>Which payment the browser came back from, and what it was for: a plan, a debt (§17) or the wallet (§18).</summary>
public sealed record ReturnedPayment(Guid Id, OnlinePaymentPurpose Purpose);
