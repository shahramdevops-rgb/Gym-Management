namespace Gym.Application.OnlinePayments.StartDebtPayment;

/// <param name="Items">What the member ticked, each with the figure they read; the payment is all of it added up.</param>
public sealed record StartDebtPaymentCommand(IReadOnlyList<OwedItem> Items);
