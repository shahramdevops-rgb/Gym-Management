using System.Linq.Expressions;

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
    /// What one wallet row does to its balance. Four kinds of row, two directions. Money from
    /// outside: a charge (payment) adds, giving it back (refund) takes off. The method Wallet is the
    /// other side of the same wallet: paying an item from it takes off, and the refund that returns
    /// that money adds. <see cref="WalletRules.MovementOf"/> says the same for a row already read; the
    /// database cannot call it. Not private, for the member list's own query
    /// (<see cref="Members.ListMembers.MemberListRows"/>), which works a balance out beside its other columns.
    /// </summary>
    internal static readonly Expression<Func<Payment, decimal>> Movement = payment =>
        (payment.Method == PaymentMethod.Wallet) == (payment.Kind == PaymentKind.Refund)
            ? payment.Amount
            : -payment.Amount;

    /// <summary>
    /// The member's balance now. Before money is taken off a wallet it has to be read under the
    /// member's lock, or two payments at once would both see the whole of it.
    /// </summary>
    public static Task<decimal> GetBalanceAsync(IAppDbContext db, Guid memberId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.WalletMemberId == memberId)
            .SumAsync(Movement, cancellationToken);
    }

    /// <summary>
    /// What the wallet held just before one of its rows: the rows older than it, by the moment and
    /// then by the id, which is how its movements are listed. Where "what was left" starts for a page.
    /// </summary>
    public static Task<decimal> GetBalanceBeforeAsync(
        IAppDbContext db, Guid memberId, DateTimeOffset paidAt, Guid paymentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.WalletMemberId == memberId)
            .Where(payment =>
                payment.PaidAt < paidAt || (payment.PaidAt == paidAt && payment.Id.CompareTo(paymentId) < 0))
            .SumAsync(Movement, cancellationToken);
    }

    /// <summary>
    /// What the gym holds on every member's wallet now («موجودی کیف پول اعضا»): the balances added
    /// up. No balance is ever below zero, so none hides what is owed to another member.
    /// </summary>
    public static Task<decimal> GetTotalHeldAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.WalletMemberId != null)
            .SumAsync(Movement, cancellationToken);
    }

    /// <summary>
    /// Whether money of the gateway was ever put on this wallet, which decides how its balance may be given
    /// back (§18 <i>Money back</i>): by an online charge, or by the cancel of something paid online, which
    /// would otherwise be the way from a card to cash.
    /// </summary>
    public static Task<bool> WasChargedOnlineAsync(IAppDbContext db, Guid memberId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments.AnyAsync(
            payment => payment.WalletMemberId == memberId
                && ((payment.Kind == PaymentKind.Payment && payment.Method == PaymentMethod.Online)
                    || payment.ArrivedBy == PaymentMethod.Online),
            cancellationToken);
    }

    /// <summary>
    /// What the desk took by one method and is on this wallet, less what it has given back by it: the most
    /// that something entered by mistake can have been. It came as a charge, or was paid for something
    /// cancelled since (§18 <i>What is cancelled goes to the wallet first</i>).
    /// </summary>
    public static Task<decimal> GetTakenAtTheDeskAsync(
        IAppDbContext db, Guid memberId, PaymentMethod method, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        // The method Wallet is an item paid from it, which the desk took nothing for.
        return db.Payments
            .Where(payment => payment.WalletMemberId == memberId
                && ((payment.Method == method && payment.Method != PaymentMethod.Wallet) || payment.ArrivedBy == method))
            .SumAsync(
                payment => payment.Kind == PaymentKind.Payment || payment.ArrivedBy != null ? payment.Amount : -payment.Amount,
                cancellationToken);
    }

    /// <summary>Whether any wallet has ever held money: charged, or by the cancel of something paid.</summary>
    public static Task<bool> IsUsedAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments.AnyAsync(payment => payment.WalletMemberId != null, cancellationToken);
    }
}
