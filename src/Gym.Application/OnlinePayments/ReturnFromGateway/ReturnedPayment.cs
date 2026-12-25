namespace Gym.Application.OnlinePayments.ReturnFromGateway;

/// <summary>Which payment the browser came back from, and whether it was for a plan or for the wallet (§18).</summary>
public sealed record ReturnedPayment(Guid Id, bool IsWalletCharge);
