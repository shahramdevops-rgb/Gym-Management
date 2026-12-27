using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

namespace Gym.Application.Payments;

/// <summary>
/// Paying for a member's items from their wallet (BUSINESS_RULES.md §18 <i>Paying from it</i>), in one
/// place for every handler that registers a payment, and the way back for the three refunders.
/// </summary>
/// <remarks>
/// Nothing here asks the Owner's switch: it stops charging, while a balance stays its member's money
/// and can always be spent.
/// </remarks>
public static class WalletSpending
{
    /// <summary>
    /// Whose wallet a row on an item moves: the item's own member for the method Wallet, nobody for
    /// any other. The wallet is never named by the request, so nobody pays from another member's.
    /// </summary>
    /// <param name="method">How the item is paid, or how its money goes back.</param>
    /// <param name="itemMemberId">The item's member; <c>null</c> for a guest's or a walk-in's.</param>
    public static Guid? WalletOf(PaymentMethod method, Guid? itemMemberId) =>
        method == PaymentMethod.Wallet ? itemMemberId : null;

    /// <summary>
    /// Whether <paramref name="amount"/> may be paid for these items by this method. Anything but the
    /// wallet always may. The wallet may when the items have a member, each is something a wallet pays
    /// for, and the balance covers the amount.
    /// </summary>
    /// <remarks>
    /// The caller holds the member's lock (<see cref="IAppDbContext.LockMemberAsync"/>). Without it two
    /// payments at once would both see the whole balance and together spend more than it.
    /// </remarks>
    public static async Task<Result> CheckAsync(
        IAppDbContext db, PaymentMethod method, Guid? itemMemberId, decimal amount,
        IEnumerable<PaidItem> items, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(items);

        if (method != PaymentMethod.Wallet)
        {
            return Result.Success();
        }

        if (itemMemberId is not { } memberId)
        {
            return Result.Failure(WalletErrors.OnlyForMembers);
        }

        if (!items.All(item => WalletRules.CanPayFor(item.Kind, item.ServiceKind)))
        {
            return Result.Failure(WalletErrors.CannotPayForThis);
        }

        var balance = await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken);

        return amount > balance ? Result.Failure(WalletErrors.NotEnoughBalance) : Result.Success();
    }
}

/// <summary>What is being paid for, as far as a wallet cares.</summary>
/// <param name="ServiceKind">A service charge's kind; <c>null</c> for anything else.</param>
public sealed record PaidItem(PaymentTargetKind Kind, ServiceChargeKind? ServiceKind = null);
