using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Discounts;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Notifications.SendWelcome;
using Gym.Application.Payments;
using Gym.Application.Subscriptions;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.BuyPlanFromWallet;

/// <summary>
/// A signed-in member buys a plan for themselves from their own wallet (BUSINESS_RULES.md §18
/// <i>Paying from it</i>): the plan and its payment are written at once, with no gateway.
/// </summary>
/// <remarks>
/// <para>
/// <b>§17's rules for who may buy and when, without its switch.</b> <c>OnlinePayments:Enabled</c> closes
/// the gateway, and nothing here goes near it. The wallet's own switch is not asked either: it stops
/// charging, while a balance stays its member's money.
/// </para>
/// <para>
/// <b>Sent twice, bought once.</b> The phone may lose the answer and send the same purchase again. The
/// first day the member saw is what tells the two apart: once the plan is written, that day belongs to
/// it, and the second request is answered with the plan it asked for. It is looked for before anything
/// else, the bank included: a repeat must hear about its own plan, whatever has come after it. And once
/// more under the member's lock, so of two sent at the same moment the second finds the first one's plan.
/// </para>
/// </remarks>
public sealed class BuyPlanFromWalletHandler(
    IAppDbContext db,
    EarlierPurchases earlier,
    SubscriptionSeller seller,
    SubscriptionReceipts receipts,
    Welcomes welcomes,
    IGymCalendar calendar,
    TimeProvider time)
{
    public async Task<Result<BoughtFromWalletResponse>> Handle(
        Guid siteAccountId, BuyPlanFromWalletCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<BoughtFromWalletResponse>(member.Error);
        }

        var memberId = member.Value.Id;

        if (await AnswerToRepeatAsync(memberId, command, cancellationToken) is { } before)
        {
            return before;
        }

        // Paid at the bank and never came back: that plan is written now, and this one would be a
        // second by mistake. Asked before the transaction, since the bank may take seconds.
        if (await earlier.WasPlanPaidAsync(memberId, cancellationToken))
        {
            return Result.Failure<BoughtFromWalletResponse>(OnlinePaymentErrors.EarlierPaymentRecorded);
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        if (await AnswerToRepeatAsync(memberId, command, cancellationToken) is { } meanwhile)
        {
            return meanwhile;
        }

        var today = calendar.Today();
        var allowed = await PlanPurchaseRules.CheckAsync(db, memberId, today, paid: null, cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<BoughtFromWalletResponse>(allowed.Error);
        }

        var added = await seller.AddMembershipAsync(
            member.Value, command.SessionCount, command.DiscountCode, today, cancellationToken);
        if (added.IsFailure)
        {
            return Result.Failure<BoughtFromWalletResponse>(added.Error);
        }

        var plan = added.Value;
        if (plan.Price != command.Amount || plan.StartDate != command.StartDate)
        {
            // Nothing is saved, so nothing is sold.
            return Result.Failure<BoughtFromWalletResponse>(OnlinePaymentErrors.OfferChanged);
        }

        var walletMayPay = await WalletSpending.CheckAsync(
            db, PaymentMethod.Wallet, memberId, plan.Price, [new PaidItem(PaymentTargetKind.Subscription)], cancellationToken);
        if (walletMayPay.IsFailure)
        {
            return Result.Failure<BoughtFromWalletResponse>(walletMayPay.Error);
        }

        var paid = Payment.RegisterFromWalletInApp(plan.Id, plan.Price, time.GetUtcNow(), memberId);
        if (paid.IsFailure)
        {
            return Result.Failure<BoughtFromWalletResponse>(paid.Error);
        }

        db.Payments.Add(paid.Value);

        // Unreachable while every writer takes the lock, as in SubscriptionSeller; the database refuses
        // one that does not.
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (ExclusionConstraintException exception) when (exception.ConstraintName == SubscriptionConstraints.NoOverlap)
        {
            return Result.Failure<BoughtFromWalletResponse>(SubscriptionErrors.ChangedConcurrently);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == DiscountConstraints.OneUsePerMember)
        {
            return Result.Failure<BoughtFromWalletResponse>(DiscountErrors.AlreadyUsed);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<BoughtFromWalletResponse>(SubscriptionErrors.ChangedConcurrently);
        }

        // As at the desk (§10), after the commit. Not the request's token: the plan is bought, so an app
        // that went away now must not cost its member the SMS that says so.
        await receipts.QueueIfEarnedAsync(plan.Id, owedBefore: plan.Price, amount: plan.Price, CancellationToken.None);
        await welcomes.QueueIfFirstPlanAsync(plan.Id, CancellationToken.None);

        return BoughtFromWalletResponse.From(
            plan, await WalletLedger.GetBalanceAsync(db, memberId, CancellationToken.None));
    }

    /// <summary>
    /// The answer to a request that bought its plan before, or <c>null</c> when it has not. A member's
    /// plans never share a day, so at most one that is not cancelled starts on the day the request names;
    /// it is this one's when it is the same plan at the same price, bought in the app from the wallet: not
    /// one the desk sold, whose debt an online charge paid (that payment is one of a settlement).
    /// </summary>
    private async Task<Result<BoughtFromWalletResponse>?> AnswerToRepeatAsync(
        Guid memberId, BuyPlanFromWalletCommand command, CancellationToken cancellationToken)
    {
        var same = await db.Subscriptions.AsNoTracking()
            .Where(plan => plan.MemberId == memberId && !plan.IsSingleSession)
            .Where(plan =>
                plan.StartDate == command.StartDate
                && plan.TotalSessions == command.SessionCount
                && plan.Price == command.Amount)
            .Where(plan => db.Payments.Any(payment =>
                payment.SubscriptionId == plan.Id
                && payment.Kind == PaymentKind.Payment
                && payment.Method == PaymentMethod.Wallet
                && payment.ReceivedByUserId == null
                && payment.SettlementId == null))
            .ToListAsync(cancellationToken);

        if (same.SingleOrDefault(plan => plan.CancelledAt is null) is { } bought)
        {
            return BoughtFromWalletResponse.From(bought, await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken));
        }

        return command.IsRepeat && same.Count > 0
            ? Result.Failure<BoughtFromWalletResponse>(OnlinePaymentErrors.BoughtPlanCancelled)
            : null;
    }
}
