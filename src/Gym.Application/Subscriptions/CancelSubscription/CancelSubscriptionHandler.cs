using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Domain.Common;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Subscriptions.CancelSubscription;

/// <summary>
/// Cancels a subscription nobody has used yet and puts everything paid on it on its member's wallet, in one
/// transaction (BUSINESS_RULES.md §4 Cancel, §18 <i>What is cancelled goes to the wallet first</i>). Owner
/// only. Queued subscriptions are not moved earlier.
/// </summary>
/// <remarks>
/// Before 6.5.37 the payments were left alone and the refund was a second step, which at the gym
/// was once forgotten: the money stayed against a subscription that owed nothing.
/// </remarks>
public sealed class CancelSubscriptionHandler(
    IAppDbContext db, IGymCalendar calendar, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result<SubscriptionResponse>> Handle(Guid id, CancelSubscriptionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var subscription = await db.Subscriptions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (subscription is null)
        {
            return Result.Failure<SubscriptionResponse>(SubscriptionErrors.NotFound);
        }

        // What goes on the wallet is what the payments add up to, so that sum is read under the
        // per-member lock a payment takes: a payment arriving at this moment either lands first
        // and goes there too, or waits and then finds the subscription cancelled. A check-in
        // takes the same lock, and changing UsedSessions changes the row's xmin, so a session
        // consumed since the read above fails the save and rolls the money's rows back with it.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(subscription.MemberId, cancellationToken);

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Cancelling a subscription was called without an authenticated user.");

        var today = calendar.Today();
        var now = time.GetUtcNow();

        var cancelled = subscription.Cancel(command.Reason, today, now);
        if (cancelled.IsFailure)
        {
            return Result.Failure<SubscriptionResponse>(cancelled.Error);
        }

        var returned = await CancelledMoney.ReturnOrUndoAsync(
            db, CancelledItem.Of(subscription), subscription.CancellationReason!, command.NeverReceivedAmount, userId, now, cancellationToken);
        if (returned.IsFailure)
        {
            return Result.Failure<SubscriptionResponse>(returned.Error);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<SubscriptionResponse>(SubscriptionErrors.ChangedConcurrently);
        }

        // Net paid is zero by now: whatever had been collected has just gone to the wallet.
        var netPaid = await PaymentLedger.GetNetPaidAsync(db, subscription.Id, cancellationToken);

        return SubscriptionResponse.From(subscription, today, netPaid);
    }
}
