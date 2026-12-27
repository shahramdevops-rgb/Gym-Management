using Gym.Application.Common;
using Gym.Application.Discounts;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Notifications.SendWelcome;
using Gym.Application.Payments;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Application.Subscriptions;

/// <summary>
/// The part every sale shares: price it from today's price list, place it in the member's calendar
/// and save it (BUSINESS_RULES.md §3, §4). The handlers decide which member and which numbers; this
/// decides when and at what price.
/// </summary>
/// <remarks>
/// Each sale comes in two forms. <c>Sell…Async</c> is a sale on its own: it opens the transaction,
/// takes the member's lock and commits. <c>Add…Async</c> is the same sale inside a transaction the
/// caller already holds, for check-in, which sells and lets the member in as one operation
/// (BUSINESS_RULES.md §7 <i>Confirming at the front desk</i>, roadmap 6.5.7). Only a sale on its
/// own takes its money off the member's wallet (§18 <i>By itself</i>) and asks for the SMS it earns;
/// check-in does both itself, with <see cref="PayFromWalletAsync"/> and after its own commit.
/// </remarks>
public sealed class SubscriptionSeller(
    IAppDbContext db, IGymCalendar calendar, TimeProvider time, ICurrentUser currentUser,
    SubscriptionReceipts receipts, Welcomes welcomes)
{
    /// <summary>A plan of so many sessions, for the days they give: assign and renew.</summary>
    /// <param name="discountCode">As the desk typed it; <c>null</c> without one (§3 <i>Discount codes</i>).</param>
    /// <param name="leaveWallet">The desk chose to leave the member's wallet alone this time (§18).</param>
    public async Task<Result<SubscriptionResponse>> SellMembershipAsync(
        Member member, int sessionCount, string? discountCode, bool leaveWallet, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        // One sale per member at a time: a second sale for the same member waits here until the
        // first commits, then reads its subscription and queues after it. Without the lock both
        // would read the same calendar and pick the same start date.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(member.Id, cancellationToken);

        var today = calendar.Today();
        var added = await AddMembershipAsync(member, sessionCount, discountCode, today, cancellationToken);
        if (added.IsFailure)
        {
            return Result.Failure<SubscriptionResponse>(added.Error);
        }

        var saved = await SaveAsync(added.Value, transaction, today, leaveWallet, cancellationToken);

        // After the commit (BUSINESS_RULES.md §10 The welcome): the member's first plan earns one.
        if (saved.IsSuccess)
        {
            await welcomes.QueueIfFirstPlanAsync(added.Value.Id, cancellationToken);
        }

        return saved;
    }

    /// <summary>
    /// A free plan the Owner gives from the profile (BUSINESS_RULES.md §4 <i>Free plan</i>, task
    /// 6.5.39): placed in the member's calendar like any plan, at price 0. The locker box gives one
    /// with the check-in through <see cref="AddFreeMembershipAsync"/>. Its welcome is asked for as
    /// any first plan's.
    /// </summary>
    public async Task<Result<SubscriptionResponse>> SellFreeMembershipAsync(
        Member member, int sessionCount, string reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(reason);

        // The same lock and order as a paid sale: a free plan and a paid one for the same member at
        // the same moment still queue one after the other.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(member.Id, cancellationToken);

        var today = calendar.Today();
        var added = await AddFreeMembershipAsync(member, sessionCount, reason, today, cancellationToken);
        if (added.IsFailure)
        {
            return Result.Failure<SubscriptionResponse>(added.Error);
        }

        var saved = await SaveAsync(added.Value, transaction, today, leaveWallet: true, cancellationToken);

        if (saved.IsSuccess)
        {
            await welcomes.QueueIfFirstPlanAsync(added.Value.Id, cancellationToken);
        }

        return saved;
    }

    /// <summary>
    /// One visit for today (BUSINESS_RULES.md §4 <i>Single-session subscriptions</i>). It reads no
    /// calendar and moves nothing, but it still takes the member's lock, so it cannot land between a
    /// membership sale's read and its write.
    /// </summary>
    public async Task<Result<SubscriptionResponse>> SellSingleVisitAsync(
        Member member, bool leaveWallet, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(member.Id, cancellationToken);

        var today = calendar.Today();
        var added = await AddSingleVisitAsync(member, today, cancellationToken);
        if (added.IsFailure)
        {
            return Result.Failure<SubscriptionResponse>(added.Error);
        }

        return await SaveAsync(added.Value, transaction, today, leaveWallet, cancellationToken);
    }

    /// <summary>
    /// Takes the price of a subscription just added to the context off its member's wallet, as far as it
    /// goes (BUSINESS_RULES.md §18 <i>By itself</i>). The caller holds the member's lock and saves, and
    /// after its commit asks for the receipt this may have earned.
    /// </summary>
    /// <returns>What was taken.</returns>
    public Task<decimal> PayFromWalletAsync(Subscription subscription, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("A sale at the desk was made without an authenticated user.");

        return AutomaticWallet.PayForAsync(
            db, subscription.MemberId, new PaidItem(PaymentTargetKind.Subscription), subscription.Id,
            subscription.Price, userId, time.GetUtcNow(), cancellationToken);
    }

    /// <summary>
    /// Prices and places a plan and adds it to the context, unsaved. The caller must already hold
    /// the member's lock inside its own transaction, and saves.
    /// </summary>
    public async Task<Result<Subscription>> AddMembershipAsync(
        Member member, int sessionCount, string? discountCode, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        var canReceive = member.EnsureCanReceiveSubscription();
        if (canReceive.IsFailure)
        {
            return Result.Failure<Subscription>(canReceive.Error);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);

        var startDate = await NextPlanStartAsync(member.Id, today, cancellationToken);

        // Priced first without the code: a count no plan has, or a price not set, is what the desk should hear.
        var created = Subscription.CreateMembership(member.Id, sessionCount, prices.SessionPrice, startDate);
        if (created.IsFailure)
        {
            return created;
        }

        if (!string.IsNullOrWhiteSpace(discountCode))
        {
            var discount = await DiscountRules.TakeAsync(
                db, discountCode, member.Id, created.Value.FullPrice, today, time.GetUtcNow(), cancellationToken);
            if (discount.IsFailure)
            {
                return Result.Failure<Subscription>(discount.Error);
            }

            created = Subscription.CreateMembership(member.Id, sessionCount, prices.SessionPrice, startDate, discount.Value);
        }

        db.Subscriptions.Add(created.Value);

        return created;
    }

    /// <summary>
    /// Places a plan whose money the gateway has already verified (BUSINESS_RULES.md §17) and adds it
    /// to the context, unsaved. The caller must already hold the member's lock inside its own
    /// transaction, and saves it with the payment.
    /// </summary>
    /// <remarks>
    /// Nothing is refused here, a deactivated member included: the gym holds the money, so the plan
    /// has to stand for it in the books. Whether the member may buy was asked before the money was
    /// verified; the desk cancels and refunds what should not have been sold.
    /// </remarks>
    /// <param name="sessionPrice">The price of a session as the payment started, not today's.</param>
    /// <param name="discount">What a code took off it then, whatever became of the code since.</param>
    public async Task<Subscription> AddPaidOnlineMembershipAsync(
        Guid memberId, int sessionCount, decimal sessionPrice, AppliedDiscount? discount, DateOnly today,
        CancellationToken cancellationToken)
    {
        var startDate = await NextPlanStartAsync(memberId, today, cancellationToken);

        var created = Subscription.CreateMembership(memberId, sessionCount, sessionPrice, startDate, discount);
        if (created.IsFailure)
        {
            // The numbers passed these same rules when the payment started.
            throw new InvalidOperationException($"A plan paid for online could not be written: {created.Error.Code}.");
        }

        db.Subscriptions.Add(created.Value);

        return created.Value;
    }

    /// <summary>
    /// Places a free plan (BUSINESS_RULES.md §4 <i>Free plan</i>) and adds it to the context, unsaved.
    /// It reads no price. The caller must already hold the member's lock inside its own transaction,
    /// and saves; who may give it is the caller's to check.
    /// </summary>
    public async Task<Result<Subscription>> AddFreeMembershipAsync(
        Member member, int sessionCount, string reason, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(reason);

        var canReceive = member.EnsureCanReceiveSubscription();
        if (canReceive.IsFailure)
        {
            return Result.Failure<Subscription>(canReceive.Error);
        }

        var startDate = await NextPlanStartAsync(member.Id, today, cancellationToken);

        var created = Subscription.CreateFreeMembership(member.Id, sessionCount, reason, startDate);
        if (created.IsFailure)
        {
            return created;
        }

        db.Subscriptions.Add(created.Value);

        return created;
    }

    /// <summary>
    /// Prices a single visit for today and adds it to the context, unsaved. The caller must already
    /// hold the member's lock inside its own transaction, and saves.
    /// </summary>
    public async Task<Result<Subscription>> AddSingleVisitAsync(
        Member member, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        var canReceive = member.EnsureCanReceiveSubscription();
        if (canReceive.IsFailure)
        {
            return Result.Failure<Subscription>(canReceive.Error);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);

        var created = Subscription.CreateSingleVisit(member.Id, prices.SingleVisitPrice, today);
        if (created.IsFailure)
        {
            return created;
        }

        db.Subscriptions.Add(created.Value);

        return created;
    }

    /// <summary>
    /// Where a new plan starts: today, or the day after the member's latest plan (BUSINESS_RULES.md
    /// §4). Only subscriptions that still cover today or later decide it; ones that ended before
    /// today or were cancelled do not. Single-session ones never do either: a member who dropped in
    /// today would otherwise have the plan they buy an hour later start tomorrow.
    /// </summary>
    /// <remarks>
    /// The plans are read tracked, because an exhausted one may be closed early here and must be
    /// saved together with the new one.
    /// </remarks>
    private async Task<DateOnly> NextPlanStartAsync(Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        var currentOrQueued = await db.Subscriptions
            .Where(s => s.MemberId == memberId && s.CancelledAt == null && s.EndDate >= today
                        && !s.IsSingleSession)
            .ToListAsync(cancellationToken);

        return SubscriptionSchedule.NextStartDate(today, currentOrQueued);
    }

    private async Task<Result<SubscriptionResponse>> SaveAsync(
        Subscription subscription,
        IDbContextTransaction transaction,
        DateOnly today,
        bool leaveWallet,
        CancellationToken cancellationToken)
    {
        var paid = leaveWallet ? 0m : await PayFromWalletAsync(subscription, cancellationToken);

        // The lock makes these unreachable in normal use. They remain for a writer that does not
        // take the lock: the exclusion constraint still refuses the overlap, and xmin a second
        // change to the same subscription.
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (ExclusionConstraintException exception) when (exception.ConstraintName == SubscriptionConstraints.NoOverlap)
        {
            return Result.Failure<SubscriptionResponse>(SubscriptionErrors.ChangedConcurrently);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == DiscountConstraints.OneUsePerMember)
        {
            return Result.Failure<SubscriptionResponse>(DiscountErrors.AlreadyUsed);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<SubscriptionResponse>(SubscriptionErrors.ChangedConcurrently);
        }

        // Not the request's token: the plan is sold and paid, so a browser that went away now must not
        // cost the member the SMS that says so.
        if (paid > 0)
        {
            await receipts.QueueIfEarnedAsync(
                subscription.Id, owedBefore: subscription.Price, amount: paid, CancellationToken.None);
        }

        return SubscriptionResponse.From(subscription, today, new SubscriptionMoney(paid, BoughtOnline: false));
    }
}
