using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Discounts;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Notifications.SendWelcome;
using Gym.Application.Payments;
using Gym.Application.Subscriptions;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// Finds out what became of one online payment and records it (BUSINESS_RULES.md §17 <i>The
/// payment</i>, ADR 0012). The member's return from the bank and the background job both come here,
/// so there is one place that turns the gateway's word into a plan, or into money on a wallet (§18).
/// </summary>
/// <remarks>
/// <para>
/// <b>Only the gateway is believed.</b> Whoever calls this says no more than «look at this one now».
/// </para>
/// <para>
/// <b>Asked, accepted, verified, recorded.</b> The member's right to buy is checked again before the
/// money is verified: money not verified goes back by itself, so that is the last moment the gym can
/// say no without owing anyone a refund. Its yes is saved first (<see cref="OnlinePayment.Accept"/>);
/// from there on the plan is written whatever has changed since.
/// </para>
/// <para>
/// <b>A charge is always accepted.</b> There is nothing that can no longer be sold: the money goes on
/// its member's own wallet, also when they were deactivated or the wallet filled up while they were at
/// the bank (§18 <i>Charging it</i>). What they owed is paid out of it at once, as at the desk.
/// </para>
/// <para>
/// <b>Safe to repeat, and to do twice at once.</b> No lock is held while the gateway is asked, which
/// may take seconds; two callers may both verify, and the gateway says yes to both. Every change is
/// made under the member's lock on the row as it is then, so the second caller finds it paid and
/// writes nothing. If the app stops after the yes, or the gateway's answer to it is lost, the row
/// stays open and the next look finds the gateway's «verified».
/// </para>
/// </remarks>
public sealed partial class OnlinePaymentSettler(
    IAppDbContext db,
    IPaymentGateway gateway,
    IGymCalendar calendar,
    TimeProvider time,
    SubscriptionSeller seller,
    SubscriptionReceipts receipts,
    Welcomes welcomes,
    ILogger<OnlinePaymentSettler> logger)
{
    /// <summary>
    /// How long a payment may stay unfinished at the bank before it counts as failed. Far beyond the
    /// minutes a payment page lives, so it closes only what nobody will ever finish.
    /// </summary>
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(24);

    /// <summary>
    /// The same for one the gateway gives no usable answer about, or one accepted that it does not
    /// verify. Much longer, because its money may have come: a week covers any outage, and no question
    /// should be asked for ever. Money the gateway calls verified is never given up.
    /// </summary>
    public static readonly TimeSpan GiveUpUnansweredAfter = TimeSpan.FromDays(7);

    public async Task SettleAsync(Guid onlinePaymentId, CancellationToken cancellationToken)
    {
        var payment = await db.OnlinePayments.AsNoTracking()
            .SingleAsync(row => row.Id == onlinePaymentId, cancellationToken);
        if (payment.Status is OnlinePaymentStatus.Paid or OnlinePaymentStatus.NotAccepted)
        {
            return;
        }

        if (payment.Authority is not { } authority)
        {
            // It never reached the gateway, so nobody was sent to the bank with it.
            await FailAsync(payment, cancellationToken);
            return;
        }

        var state = await gateway.AskAsync(authority, cancellationToken);
        switch (state)
        {
            case GatewayPaymentState.Paid or GatewayPaymentState.Verified:
                // Verified already means it was accepted before and not recorded: the app stopped in between.
                var isVerified = state == GatewayPaymentState.Verified;
                if (await AcceptAsync(payment, isVerified, cancellationToken))
                {
                    await VerifyAndRecordAsync(payment, authority, isVerified, cancellationToken);
                }

                break;

            case GatewayPaymentState.Failed or GatewayPaymentState.Reversed:
                await FailAsync(payment, cancellationToken);
                break;

            case GatewayPaymentState.InBank:
                if (payment.AcceptedAt is null)
                {
                    await GiveUpIfOlderAsync(payment, GiveUpAfter, cancellationToken);
                }
                else
                {
                    await GiveUpUnansweredAsync(payment, cancellationToken);
                }

                break;

            default:
                // No answer: nothing is known, so nothing is said. The job asks again.
                await GiveUpUnansweredAsync(payment, cancellationToken);
                break;
        }
    }

    /// <summary>
    /// The gym's yes or no to money the member has paid, decided and saved under the member's lock:
    /// neither the desk selling a plan nor another caller can come between the check and the yes.
    /// </summary>
    /// <param name="isVerified">The money is the gym's already, so there is nothing left to decide.</param>
    /// <returns>Whether to go on and verify it.</returns>
    private async Task<bool> AcceptAsync(OnlinePayment payment, bool isVerified, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var row = await LockAndReadAsync(payment, cancellationToken);
        if (row.Status is OnlinePaymentStatus.Paid or OnlinePaymentStatus.NotAccepted)
        {
            return false;
        }

        // Decided once: after a yes the verification may have reached the gateway, answer or not.
        var allowed = isVerified || row.AcceptedAt is not null || row.IsWalletCharge
            ? Result.Success()
            : await PlanPurchaseRules.CheckAsync(db, row.MemberId, calendar.Today(), paid: row, cancellationToken);

        if (allowed.IsSuccess)
        {
            row.Accept(time.GetUtcNow());
        }
        else
        {
            row.MarkNotAccepted(time.GetUtcNow());
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (allowed.IsFailure)
        {
            LogNotAccepted(logger, payment.Id, allowed.Error.Code);
        }

        return allowed.IsSuccess;
    }

    private async Task VerifyAndRecordAsync(
        OnlinePayment payment, string authority, bool isVerified, CancellationToken cancellationToken)
    {
        var verification = await gateway.VerifyAsync(authority, payment.Amount, cancellationToken);
        if (!verification.IsVerified)
        {
            if (isVerified)
            {
                // The gym has this money and no plan is written for it: asked again for as long as it takes.
                LogVerifiedNotRecorded(logger, payment.Id);
                return;
            }

            LogNotVerified(logger, payment.Id);
            await GiveUpUnansweredAsync(payment, cancellationToken);
            return;
        }

        // The money is the gym's from here on: a caller who has gone away must not stop the record.
        try
        {
            await RecordAsync(payment, verification, CancellationToken.None);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == DiscountConstraints.OneUsePerMember)
        {
            // Given up long ago, and the member bought with the same code since: a person has to decide.
            LogDiscountUsedSince(logger, payment.Id);
        }
    }

    /// <summary>The plan with its payment, or the wallet's charge, and the attempt's outcome: all or nothing.</summary>
    private async Task RecordAsync(OnlinePayment payment, GatewayVerification verification, CancellationToken cancellationToken)
    {
        Guid? subscriptionId;
        IReadOnlyList<SettlementShare> settled = [];

        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            var row = await LockAndReadAsync(payment, cancellationToken);
            if (row.Status == OnlinePaymentStatus.Paid)
            {
                return;
            }

            var now = time.GetUtcNow();
            subscriptionId = row is { SessionCount: { } sessions, SessionPrice: { } sessionPrice }
                ? (await seller.AddPaidOnlineMembershipAsync(
                    row.MemberId, sessions, sessionPrice, row.Discount, calendar.Today(), cancellationToken)).Id
                : null;

            var money = subscriptionId is { } planId
                ? Payment.RegisterOnlineForSubscription(planId, row.Amount, verification.ReferenceNumber, now)
                : Payment.RegisterOnlineWalletCharge(row.MemberId, row.Amount, verification.ReferenceNumber, now, onlinePaymentId: row.Id);
            if (money.IsFailure)
            {
                // The amount passed stricter limits when it started, and the reference is the gateway's number.
                throw new InvalidOperationException($"A verified online payment could not be written: {money.Error.Code}.");
            }

            db.Payments.Add(money.Value);
            if (row.IsWalletCharge)
            {
                var balance = await WalletLedger.GetBalanceAsync(db, row.MemberId, cancellationToken);
                settled = await AutomaticWallet.SettleDebtsAsync(db, money.Value, balance + row.Amount, cancellationToken);
            }

            row.MarkPaid(money.Value.Id, verification.ReferenceNumber, verification.CardNumber, now);

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // After the commit, as at the desk (§10): the receipt of a plan now fully paid, and the
        // welcome if it is the member's first. A charge sends nothing of its own: §18's SMS is the proof of
        // cash handed over at the desk, and here the bank sends its own. A plan it cleared earns its receipt.
        if (subscriptionId is { } sold)
        {
            await receipts.QueueIfEarnedAsync(sold, owedBefore: payment.Amount, amount: payment.Amount, cancellationToken);
            await welcomes.QueueIfFirstPlanAsync(sold, cancellationToken);
        }

        await receipts.QueueForSettledAsync(settled, cancellationToken);
    }

    /// <returns>Whether it was given up.</returns>
    private async Task<bool> GiveUpIfOlderAsync(OnlinePayment payment, TimeSpan limit, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (now - payment.StartedAt < limit)
        {
            return false;
        }

        return await FailAsync(payment, cancellationToken);
    }

    private async Task GiveUpUnansweredAsync(OnlinePayment payment, CancellationToken cancellationToken)
    {
        if (await GiveUpIfOlderAsync(payment, GiveUpUnansweredAfter, cancellationToken))
        {
            LogNeverAnswered(logger, payment.Id);
        }
    }

    /// <summary>
    /// Closes it as not paid, unless its money was accepted since <paramref name="payment"/> was read:
    /// what the gateway said then is older than that, and the next look decides.
    /// </summary>
    /// <returns>Whether it was closed.</returns>
    private async Task<bool> FailAsync(OnlinePayment payment, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var row = await LockAndReadAsync(payment, cancellationToken);
        if (row.Status != OnlinePaymentStatus.Open || row.AcceptedAt != payment.AcceptedAt)
        {
            return false;
        }

        row.MarkFailed(time.GetUtcNow());

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    /// <summary>
    /// The row as it is once the member's lock is ours. What this context read before is forgotten
    /// first: EF Core would otherwise hand back that copy instead of the row's new values.
    /// </summary>
    private async Task<OnlinePayment> LockAndReadAsync(OnlinePayment payment, CancellationToken cancellationToken)
    {
        await db.LockMemberAsync(payment.MemberId, cancellationToken);
        db.ChangeTracker.Clear();

        return await db.OnlinePayments.SingleAsync(row => row.Id == payment.Id, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Online payment {OnlinePaymentId} was paid but not verified, because the plan can no longer be sold: {Reason}")]
    private static partial void LogNotAccepted(ILogger logger, Guid onlinePaymentId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "The gateway never answered about online payment {OnlinePaymentId}, so it was closed; look it up in the gateway's own panel")]
    private static partial void LogNeverAnswered(ILogger logger, Guid onlinePaymentId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Online payment {OnlinePaymentId} could not be verified with the gateway; it will be asked about again")]
    private static partial void LogNotVerified(ILogger logger, Guid onlinePaymentId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The gateway holds verified money for online payment {OnlinePaymentId}, but its member has bought another plan with the same discount code since, so no plan is written; give the money back, or sell the plan at the desk")]
    private static partial void LogDiscountUsedSince(ILogger logger, Guid onlinePaymentId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The gateway holds verified money for online payment {OnlinePaymentId}, but did not confirm it again, so nothing is written yet; it will be asked about again")]
    private static partial void LogVerifiedNotRecorded(ILogger logger, Guid onlinePaymentId);
}
