namespace Gym.Application.OnlinePayments.PayDebtFromWallet;

/// <param name="Items">What the member ticked, each with the figure they read; all of it comes off their wallet.</param>
public sealed record PayDebtFromWalletCommand(IReadOnlyList<OwedItem> Items);
