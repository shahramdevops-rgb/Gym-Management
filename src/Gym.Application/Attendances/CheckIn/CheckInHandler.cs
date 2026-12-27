using Gym.Application.Attendances.LastEntry;
using Gym.Application.Common;
using Gym.Application.Discounts;
using Gym.Application.Members;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Notifications.SendWelcome;
using Gym.Application.Notifications.SendWelcomeBack;
using Gym.Application.Subscriptions;
using Gym.Domain.Attendances;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Members;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Attendances.CheckIn;

/// <summary>
/// Checks a member in: consumes a session from their current subscription and gives them the
/// locker the desk chose, or a reserve place when every locker is full (BUSINESS_RULES.md §6, §7).
/// When the desk sells a single visit or a plan in the same box, the sale happens here too, in the
/// same transaction: both are saved or neither is (roadmap 6.5.7). So does a free plan, which only
/// the Owner gives (BUSINESS_RULES.md §4 <i>Free plan</i>, roadmap 6.5.39). A member whose plan is
/// frozen and who has nothing else usable today is unfrozen here too (roadmap 6.5.9). What is sold here
/// comes off the member's wallet by itself (§18 <i>By itself</i>). Front desk work, so both roles.
/// </summary>
public sealed class CheckInHandler(
    IAppDbContext db,
    IGymCalendar calendar,
    TimeProvider time,
    SubscriptionSeller seller,
    ISubscriptionPolicy policy,
    ICurrentUser currentUser,
    SubscriptionReceipts receipts,
    Welcomes welcomes,
    WelcomeBacks welcomeBacks)
{
    public async Task<Result<AttendanceResponse>> Handle(Guid memberId, CheckInCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The endpoint admits both roles for the check-in itself, so the one sale only the Owner may
        // make is refused here, before anything is read or locked.
        if (command.Sale?.Kind == CheckInSaleKind.FreeMembership && !currentUser.IsOwner)
        {
            return Result.Failure<AttendanceResponse>(SubscriptionErrors.FreeOwnerOnly);
        }

        // After today's last entry nobody comes in (BUSINESS_RULES.md §7 Last entry). Asked before
        // anything is read, locked or sold, so a sale in the same box is never made.
        var entryOpen = await LastEntrySchedules.EnsureEntryOpenAsync(db, calendar, cancellationToken);
        if (entryOpen.IsFailure)
        {
            return Result.Failure<AttendanceResponse>(entryOpen.Error);
        }

        var member = await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<AttendanceResponse>(MemberErrors.NotFound);
        }

        var canCheckIn = member.EnsureCanCheckIn();
        if (canCheckIn.IsFailure)
        {
            return Result.Failure<AttendanceResponse>(canCheckIn.Error);
        }

        // One check-in per member at a time: the second waits here until the first commits, so
        // two requests cannot both consume the last session (the same reason SubscriptionSeller
        // locks the member before reading its subscriptions).
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        var alreadyInside = await db.Attendances.AnyAsync(a => a.MemberId == memberId && a.CheckedOutAt == null, cancellationToken);
        if (alreadyInside)
        {
            return Result.Failure<AttendanceResponse>(AttendanceErrors.AlreadyCheckedIn);
        }

        var today = calendar.Today();

        Sold? sold = null;
        if (command.Sale is { } sale)
        {
            var selling = await SellAsync(member, sale, today, cancellationToken);
            if (selling.IsFailure)
            {
                return Result.Failure<AttendanceResponse>(selling.Error);
            }

            sold = selling.Value;
        }

        // Tracked, not AsNoTracking: InEffectToday may move the queue up, and those changes are
        // saved with the attendance below. Ones that ended before today cannot be used and cannot
        // be promoted, so they only matter for the error message.
        var live = await db.Subscriptions
            .Where(s => s.MemberId == memberId && s.CancelledAt == null)
            .ToListAsync(cancellationToken);

        if (live.Count == 0)
        {
            return Result.Failure<AttendanceResponse>(AttendanceErrors.NoSubscription);
        }

        // Both moves below change two subscriptions in one save: bringing a queued plan forward
        // over an exhausted one, and unfreezing (which pushes the queued plans behind it back).
        // EF writes the rows in key order, not in the order that keeps the dates apart, so the
        // no-overlap check waits for the commit and sees only the end result. The sale above has
        // already been saved and checked on its own.
        await db.DeferSubscriptionOverlapCheckAsync(cancellationToken);

        // The one usable today, not the one that ends last. A member who renewed early has a
        // queued subscription with a later end date, and taking that one would refuse them for
        // the rest of the term they already paid for.
        var subscription = SubscriptionSchedule.InEffectToday(today, live);

        // Nothing usable, but a plan is frozen: coming in ends the freeze (BUSINESS_RULES.md §4
        // Freeze, roadmap 6.5.9). Not with a sale: the desk sold something so that it would be
        // used, and a plan sold behind a frozen one must not be queued by the unfreeze below.
        int? unfrozenDays = null;
        if (subscription is null && command.Sale is null && SubscriptionSchedule.FrozenToResume(live) is { } frozen)
        {
            var unfrozen = SubscriptionSchedule.Unfreeze(frozen, today, policy.MaxFreezeDays, live);
            if (unfrozen.IsFailure)
            {
                return Result.Failure<AttendanceResponse>(unfrozen.Error);
            }

            unfrozenDays = unfrozen.Value;
            // If it ran out while frozen, ConsumeSession below refuses with Expired and nothing is
            // saved, so the plan stays frozen for the Owner to decide about.
            subscription = frozen;
        }

        if (subscription is null)
        {
            return Result.Failure<AttendanceResponse>(NothingUsableToday(today, live));
        }

        // The member's first visit on their birthday uses no session of their plan (BUSINESS_RULES.md
        // §7 Birthday visit), a plan sold in this box included. The plan must still be usable today,
        // so it meets the same refusals as ConsumeSession. The member is locked above, so a second
        // check-in cannot slip in between this question and the save; the index backs it up.
        var birthdayYear = BirthdayVisit.FreeYear(member.BirthDate, subscription, today);
        if (birthdayYear is { } year && await db.Attendances.AnyAsync(
                a => a.MemberId == memberId && a.BirthdayYear == year && a.CancelledAt == null, cancellationToken))
        {
            birthdayYear = null;
        }

        var used = birthdayYear is null ? subscription.ConsumeSession(today) : subscription.EnsureActive(today);
        if (used.IsFailure)
        {
            return Result.Failure<AttendanceResponse>(used.Error);
        }

        // The place the desk chose, after the subscription: a member who cannot come in today hears
        // why (and is offered a single visit) whichever locker was clicked. Nothing is saved on a
        // failure here, so the session consumed above goes nowhere.
        var now = time.GetUtcNow();
        int? lockerNumber = null;
        Attendance attendance;
        if (command.LockerId is { } lockerId)
        {
            var locker = await LockerChoice.CheckAsync(db, lockerId, cancellationToken);
            if (locker.IsFailure)
            {
                return Result.Failure<AttendanceResponse>(locker.Error);
            }

            lockerNumber = locker.Value;
            attendance = Attendance.CheckIn(memberId, subscription.Id, lockerId, now, birthdayYear);
        }
        else
        {
            var reserveSlot = await LockerChoice.FreeReserveSlotAsync(db, cancellationToken);
            if (reserveSlot.IsFailure)
            {
                return Result.Failure<AttendanceResponse>(reserveSlot.Error);
            }

            attendance = Attendance.CheckInOnReservePlace(memberId, subscription.Id, reserveSlot.Value, now, birthdayYear);
        }

        db.Attendances.Add(attendance);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            // Through the context, so an overlap check deferred by an unfreeze is translated too.
            await db.CommitTransactionAsync(transaction, cancellationToken);
        }
        catch (ExclusionConstraintException exception) when (exception.ConstraintName == SubscriptionConstraints.NoOverlap)
        {
            return Result.Failure<AttendanceResponse>(SubscriptionErrors.ChangedConcurrently);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == AttendanceConstraints.OneOpenPerLocker)
        {
            // Another desk gave out the same locker a moment earlier. The desk's next step is the
            // same as for one taken long ago — choose another — so the error is too.
            return Result.Failure<AttendanceResponse>(AttendanceErrors.LockerTaken);
        }
        catch (UniqueConstraintException exception)
            when (exception.ConstraintName is AttendanceConstraints.OneOpenPerMember
                or AttendanceConstraints.OneOpenPerReserveSlot
                or AttendanceConstraints.OneBirthdayVisitPerMemberAndYear)
        {
            return Result.Failure<AttendanceResponse>(AttendanceErrors.ChangedConcurrently);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<AttendanceResponse>(SubscriptionErrors.ChangedConcurrently);
        }

        // A plan sold in this box may have been paid whole from the wallet, which earns its receipt, and
        // may be the member's first (BUSINESS_RULES.md §10 The subscription receipt, The welcome). The
        // sale stands whether or not the desk is still waiting, so the receipt is not cut short with it.
        if (sold is { FromWallet: > 0 })
        {
            await receipts.QueueIfEarnedAsync(
                sold.Subscription.Id, owedBefore: sold.Subscription.Price, amount: sold.FromWallet, CancellationToken.None);
        }

        if (sold is { Subscription.IsSingleSession: false })
        {
            await welcomes.QueueIfFirstPlanAsync(sold.Subscription.Id, cancellationToken);
        }

        // The first visit after an absence SMS (BUSINESS_RULES.md §10 The welcome back).
        await welcomeBacks.QueueIfFirstVisitAsync(attendance.Id, cancellationToken);

        // BUSINESS_RULES.md §7: money owed never blocks a check-in. The visit is already committed;
        // this only tells the front desk what to mention while the member is still at the desk.
        // Read after the commit, so what the wallet paid above is no longer in it.
        var debt = await MemberDebt.GetTotalAsync(db, memberId, cancellationToken);

        return AttendanceResponse.From(attendance, lockerNumber, serviceCharges: [], debt) with
        {
            UnfrozenDays = unfrozenDays,
            PaidFromWallet = sold?.FromWallet ?? 0m,
        };
    }

    /// <summary>
    /// Sells what the desk chose and saves it inside the check-in's transaction. Saved rather than
    /// only added, so the lookup that follows finds it the way it finds any other subscription and
    /// it carries its <c>CreatedAt</c>, which decides which of two single visits is used first.
    /// Nothing is committed until the visit is: if the member still cannot come in today (a plan
    /// queued behind a frozen one, say), or the locker is gone, the sale is rolled back with it, and so is
    /// what the wallet paid for it.
    /// </summary>
    private async Task<Result<Sold>> SellAsync(Member member, CheckInSale sale, DateOnly today, CancellationToken cancellationToken)
    {
        // The validator has already required the session count for a plan and the reason for a free one.
        var added = sale.Kind switch
        {
            CheckInSaleKind.SingleVisit => await seller.AddSingleVisitAsync(member, today, cancellationToken),
            CheckInSaleKind.FreeMembership => await seller.AddFreeMembershipAsync(
                member, sale.SessionCount!.Value, sale.Reason!, today, cancellationToken),
            _ => await seller.AddMembershipAsync(member, sale.SessionCount!.Value, sale.DiscountCode, today, cancellationToken),
        };

        if (added.IsFailure)
        {
            return Result.Failure<Sold>(added.Error);
        }

        var fromWallet = sale.LeaveWallet ? 0m : await seller.PayFromWalletAsync(added.Value, cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (ExclusionConstraintException exception) when (exception.ConstraintName == SubscriptionConstraints.NoOverlap)
        {
            return Result.Failure<Sold>(SubscriptionErrors.ChangedConcurrently);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == DiscountConstraints.OneUsePerMember)
        {
            return Result.Failure<Sold>(DiscountErrors.AlreadyUsed);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<Sold>(SubscriptionErrors.ChangedConcurrently);
        }

        return new Sold(added.Value, fromWallet);
    }

    /// <param name="FromWallet">What the member's wallet paid of it.</param>
    private sealed record Sold(Subscription Subscription, decimal FromWallet);

    /// <summary>
    /// Why nothing is usable today, said the way the front desk has to say it to the member.
    /// </summary>
    /// <remarks>
    /// An exhausted subscription with a renewal queued behind it is the case worth naming. The
    /// queue only moves up once the exhausted one stops covering today (BUSINESS_RULES.md §4), so
    /// a member who used every session on the day they bought the plan and renewed the same day
    /// waits until tomorrow. Reading the reason off the queued subscription alone would answer
    /// "it has not started yet", which sounds like the sale went wrong rather than "come back
    /// tomorrow".
    /// </remarks>
    private static Error NothingUsableToday(DateOnly today, List<Subscription> live)
    {
        // Memberships only, for the same reason the promotion itself reads memberships only: a used
        // single-session subscription is exhausted by design, and pairing it with a membership queued
        // for next week would answer "come back tomorrow" when the truth is "come back on Saturday".
        var exhausted = live.Exists(s => !s.IsSingleSession && s.GetStatus(today) == SubscriptionStatus.Exhausted);
        var queued = live.Exists(s => !s.IsSingleSession && s.GetStatus(today) == SubscriptionStatus.Upcoming);
        if (exhausted && queued)
        {
            return SubscriptionErrors.NextStartsTomorrow;
        }

        // Otherwise report through the subscription the member is most likely asking about — the
        // one that ends last — and let the entity name the reason (expired, frozen, exhausted,
        // not started yet).
        return live.MaxBy(s => s.EndDate)!.ConsumeSession(today).Error;
    }
}
