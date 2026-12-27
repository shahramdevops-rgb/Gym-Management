namespace Gym.Application.OnlinePayments.PayDebtFromWallet;

/// <summary>What was paid, for the page to show at once: there is no bank to wait for.</summary>
/// <param name="Amount">What came off the wallet.</param>
/// <param name="BalanceAfter">What is on the wallet now.</param>
/// <param name="RemainingDebt">All the member still owes, what is paid at the desk only included.</param>
public sealed record DebtPaidFromWalletResponse(decimal Amount, decimal BalanceAfter, decimal RemainingDebt);
