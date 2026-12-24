using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments;

/// <summary>
/// What is on a member's wallet (BUSINESS_RULES.md §18), in one place, the way
/// <see cref="PaymentLedger"/> owns "net paid". The balance is calculated from the rows that move the
/// wallet, never stored (ADR 0013).
/// </summary>
public static class WalletLedger
{
    /// <summary>
    /// The member's balance now. Before money is taken off a wallet it has to be read under the
    /// member's lock, or two payments at once would both see the whole of it.
    /// </summary>
    public static Task<decimal> GetBalanceAsync(IAppDbContext db, Guid memberId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        // Four kinds of row, two directions. Money from outside: a charge (payment) adds, giving it
        // back (refund) takes off. The method Wallet is the other side of the same wallet: paying an
        // item from it takes off, and the refund that returns that money adds.
        return db.Payments
            .Where(payment => payment.WalletMemberId == memberId)
            .SumAsync(
                payment => (payment.Method == PaymentMethod.Wallet) == (payment.Kind == PaymentKind.Refund)
                    ? payment.Amount
                    : -payment.Amount,
                cancellationToken);
    }
}
