using Gym.Application.Common;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Notifications.SendWalletChargeSms;
using Gym.Application.Payments;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets.ChargeWallet;

/// <summary>
/// Puts money on a member's wallet at the desk (شارژ, BUSINESS_RULES.md §18 <i>Charging it</i>).
/// Owner and Staff.
/// </summary>
/// <remarks>
/// A debt never stops a charge: what the member owes for things a wallet pays for is paid out of it at
/// once, and the rest stays on the wallet (§18 <i>By itself</i>).
/// </remarks>
public sealed class ChargeWalletHandler(
    IAppDbContext db, TimeProvider time, ICurrentUser currentUser, WalletChargeSms sms, SubscriptionReceipts receipts)
{
    public async Task<Result<WalletChangeResponse>> Handle(
        Guid memberId, ChargeWalletCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // "The most a wallet may hold" is a sum over rows that no check constraint can express, so two
        // charges at once wait for each other on the member's row, as two payments do (§5). The member
        // is read after it, so one deactivated a moment ago is seen.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        var member = await db.Members.AsNoTracking()
            .Where(m => m.Id == memberId)
            .Select(m => new { m.IsActive })
            .SingleOrDefaultAsync(cancellationToken);
        if (member is null)
        {
            return Result.Failure<WalletChangeResponse>(MemberErrors.NotFound);
        }

        // Before every other rule: a charge sent twice may have filled the wallet the first time, or the
        // member may be deactivated since, and the desk has to hear that it is written.
        var isNew = await WalletRequests.CheckNewAsync(db, command.RequestId, command.Amount, command.Method, cancellationToken);
        if (isNew.IsFailure)
        {
            return Result.Failure<WalletChangeResponse>(isNew.Error);
        }

        if (!member.IsActive)
        {
            return Result.Failure<WalletChangeResponse>(MemberErrors.Inactive);
        }

        var settings = await WalletSettingsRow.CurrentAsync(db, cancellationToken);
        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        var balance = await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken);

        // What the charge pays at once does not stay on the wallet, so it is not held against its limit.
        var debt = await AutomaticWallet.GetPayableDebtAsync(db, memberId, cancellationToken);
        var allowed = settings.CheckCharge(command.Amount, balance - debt, prices.LargestPlanPrice);
        if (allowed.IsFailure)
        {
            return Result.Failure<WalletChangeResponse>(allowed.Error);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Charge wallet was called without an authenticated user.");

        // The moment is taken under the lock, so the rows of one wallet are in the order they counted.
        var registered = Payment.RegisterWalletCharge(
            memberId, command.Amount, command.Method, command.ReferenceNumber, userId, time.GetUtcNow(), command.RequestId);
        if (registered.IsFailure)
        {
            return Result.Failure<WalletChangeResponse>(registered.Error);
        }

        var charge = registered.Value;
        db.Payments.Add(charge);
        var settled = await AutomaticWallet.SettleDebtsAsync(db, charge, balance + charge.Amount, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // The member's SMS, sent in the background and never able to fail this charge (§18). Not the
        // request's token: the charge is saved, so a browser that went away now must not cost the
        // member the SMS that proves it.
        await sms.QueueAsync(charge.Id, CancellationToken.None);
        await receipts.QueueForSettledAsync(settled, CancellationToken.None);

        var paid = settled.Sum(share => share.Amount);

        return WalletChangeResponse.From(charge, balance + charge.Amount - paid, paid);
    }
}
