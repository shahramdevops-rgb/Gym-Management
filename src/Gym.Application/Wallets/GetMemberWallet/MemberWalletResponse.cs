namespace Gym.Application.Wallets.GetMemberWallet;

/// <summary>What is on a member's wallet now; zero for one who never used it.</summary>
/// <param name="WasChargedOnline">
/// Its money goes back by bank transfer only, except for a mistake at the desk (BUSINESS_RULES.md §18
/// <i>Money back</i>).
/// </param>
/// <param name="PayableDebt">
/// What a charge would pay at once: the member's debts that a wallet pays for (§18 <i>By itself</i>).
/// </param>
public sealed record MemberWalletResponse(decimal Balance, bool WasChargedOnline, decimal PayableDebt);
