using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Payments;
using Gym.Domain.Common;
using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.PayDebtFromWallet;

/// <summary>
/// A signed-in member pays some of what they owe from their own wallet (BUSINESS_RULES.md §18 <i>Paying from
/// it</i>): the ticked items, each whole, at once and with no gateway.
/// </summary>
/// <remarks>
/// <para>
/// Neither the gateway's switch nor the wallet's is asked, as for a plan (18.5): the money is the member's
/// own already.
/// </para>
/// <para>
/// <b>Sent twice, paid once.</b> The request names what the member read as owed. Once it is paid that is no
/// longer so, and the second one is refused (<c>Settlements.DebtChanged</c>) and pays nothing.
/// </para>
/// </remarks>
public sealed class PayDebtFromWalletHandler(
    IAppDbContext db, EarlierPurchases earlier, SubscriptionReceipts receipts, TimeProvider time)
{
    public async Task<Result<DebtPaidFromWalletResponse>> Handle(
        Guid siteAccountId, PayDebtFromWalletCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<DebtPaidFromWalletResponse>(member.Error);
        }

        var memberId = member.Value.Id;

        // Paid at the bank and never came back: recorded now, and this would pay it a second time. Asked
        // before the transaction, since the bank may take seconds.
        if (await earlier.WasDebtPaidAsync(memberId, cancellationToken))
        {
            return Result.Failure<DebtPaidFromWalletResponse>(OnlinePaymentErrors.EarlierDebtPaymentRecorded);
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        var owed = await DebtPaymentRules.CheckAsync(db, memberId, command.Items, paid: null, cancellationToken);
        if (owed.IsFailure)
        {
            return Result.Failure<DebtPaidFromWalletResponse>(owed.Error);
        }

        var total = owed.Value.Sum(item => item.Outstanding);
        var balance = await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken);
        if (total > balance)
        {
            return Result.Failure<DebtPaidFromWalletResponse>(WalletErrors.NotEnoughBalance);
        }

        // One moment and one settlement for all of them, so the history shows the one payment they were (§5).
        var paidAt = time.GetUtcNow();
        var settlementId = Guid.CreateVersion7();
        foreach (var item in owed.Value)
        {
            var paid = Payment.RegisterFromWalletForDebt(item.Kind, item.Id, item.Outstanding, paidAt, memberId, settlementId);
            if (paid.IsFailure)
            {
                return Result.Failure<DebtPaidFromWalletResponse>(paid.Error);
            }

            db.Payments.Add(paid.Value);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // §10, after the commit: each plan this cleared earns its receipt. Not the request's token: it is
        // paid, so an app that went away now must not cost its member the SMS that says so.
        await receipts.QueueForSettledAsync(
            owed.Value.Select(item => new SettlementShare(item, item.Outstanding)), CancellationToken.None);

        return new DebtPaidFromWalletResponse(
            total, balance - total, await MemberDebt.GetTotalAsync(db, memberId, CancellationToken.None));
    }
}
