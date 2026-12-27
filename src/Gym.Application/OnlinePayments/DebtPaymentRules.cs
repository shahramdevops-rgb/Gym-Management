using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// Whether a member may pay these debts in the app now (BUSINESS_RULES.md §17 <i>Paying a debt</i>): each is
/// still owed, exactly as they read it, and of a kind the gym itself is paid for. Asked as they start, at
/// the gateway or from their wallet, and once more before money the bank has taken is accepted, since the
/// desk may have been paid meanwhile, or have cancelled the thing.
/// </summary>
internal static class DebtPaymentRules
{
    /// <param name="read">Each item with what the member read as owed on it.</param>
    /// <param name="paid">
    /// The payment whose money is being decided, which does not stand in its own way; <c>null</c> before
    /// there is one.
    /// </param>
    /// <returns>The same items as they are owed now.</returns>
    public static async Task<Result<IReadOnlyList<SettlementItem>>> CheckAsync(
        IAppDbContext db, Guid memberId, IEnumerable<OwedItem> read, OnlinePayment? paid, CancellationToken cancellationToken)
    {
        // Accepted and not verified yet: what it pays may be paid any minute, and it still reads as owed.
        var paidId = paid?.Id;
        var earlierUnsettled = await db.OnlinePayments.AnyAsync(
            row => row.MemberId == memberId
                && row.Id != paidId
                && row.Purpose == OnlinePaymentPurpose.Debt
                && row.Status == OnlinePaymentStatus.Open
                && row.AcceptedAt != null,
            cancellationToken);
        if (earlierUnsettled)
        {
            return Result.Failure<IReadOnlyList<SettlementItem>>(OnlinePaymentErrors.EarlierDebtPaymentUnsettled);
        }

        var owed = (await MemberDebt.GetItemsAsync(db, memberId, cancellationToken)).ToDictionary(item => (item.Kind, item.Id));
        var items = new List<SettlementItem>();
        foreach (var ticked in read)
        {
            // Missing: paid, cancelled, voided, or someone else's. Another figure: a part of it was paid.
            if (!owed.TryGetValue((ticked.Kind, ticked.Id), out var current) || current.Outstanding != ticked.Outstanding)
            {
                return Result.Failure<IReadOnlyList<SettlementItem>>(SettlementErrors.DebtChanged);
            }

            if (!WalletRules.CanPayFor(current.Kind, current.ServiceKind))
            {
                return Result.Failure<IReadOnlyList<SettlementItem>>(OnlinePaymentErrors.DebtOnlyAtTheDesk);
            }

            items.Add(new SettlementItem(current.Kind, current.Id, current.StartDate, current.Outstanding));
        }

        return items;
    }
}
