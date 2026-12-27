using Gym.Domain.Payments;

namespace Gym.Application.SiteRecords.GetMyWallet;

/// <summary>What is on the signed-in member's wallet now (BUSINESS_RULES.md §18 <i>In the app</i>).</summary>
/// <param name="IsShown">
/// Whether the app speaks of a wallet at all: while the Owner's switch is on, to every member; once it is
/// off, only to one whose money is still on it.
/// </param>
/// <param name="CanBeCharged">The Owner's switch: whether the desk takes a charge now.</param>
/// <param name="OnlineCharge">What one charge in the app may be now; <c>null</c> while that is closed.</param>
/// <param name="PayableDebt">What a charge would pay at once of the member's debts (§18 <i>By itself</i>).</param>
public sealed record MyWalletResponse(
    bool IsShown, bool CanBeCharged, decimal Balance, OnlineChargeRange? OnlineCharge, decimal PayableDebt);
