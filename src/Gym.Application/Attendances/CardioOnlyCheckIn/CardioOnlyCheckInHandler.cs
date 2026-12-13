using Gym.Application.Attendances.LastEntry;
using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Application.Notifications.SendWelcomeBack;
using Gym.Domain.Attendances;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Attendances.CardioOnlyCheckIn;

/// <summary>
/// Lets a member in only for هوازی (BUSINESS_RULES.md §7 <i>Cardio-only visit</i>): no plan is
/// needed, no session is consumed, and a plan the member holds is not changed in any way, only named
/// on the visit. The visit holds the locker the desk chose or a reserve place, like any visit.
/// Front desk work, so both roles; the audit log records who let the member in this way.
/// </summary>
/// <remarks>
/// The same lock and checks as <c>CheckInHandler</c>, without the sale and without anything that
/// moves a plan (unfreezing, bringing a queued plan forward). Nothing in a subscription is written,
/// so there is no overlap check to defer.
/// </remarks>
public sealed class CardioOnlyCheckInHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time, WelcomeBacks welcomeBacks)
{
    public async Task<Result<AttendanceResponse>> Handle(Guid memberId, CardioOnlyCheckInCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // After today's last entry nobody comes in (BUSINESS_RULES.md §7 Last entry). Asked before
        // anything is read, locked or sold: a cardio-only visit is a way in like any other.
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

        // The same per-member lock as an ordinary check-in, so the two cannot both let the member in.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        var alreadyInside = await db.Attendances.AnyAsync(a => a.MemberId == memberId && a.CheckedOutAt == null, cancellationToken);
        if (alreadyInside)
        {
            return Result.Failure<AttendanceResponse>(AttendanceErrors.AlreadyCheckedIn);
        }

        // AsNoTracking: the plan is only read. Nothing on it changes, not even its sessions.
        var subscriptions = await db.Subscriptions.AsNoTracking()
            .Where(s => s.MemberId == memberId && s.CancelledAt == null)
            .ToListAsync(cancellationToken);

        // Only for showing: a member with no plan in effect comes in all the same, on no plan.
        var planId = SubscriptionSchedule.PlanForCardioOnly(calendar.Today(), subscriptions)?.Id;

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
            attendance = Attendance.CheckInCardioOnly(memberId, planId, lockerId, now);
        }
        else
        {
            var reserveSlot = await LockerChoice.FreeReserveSlotAsync(db, cancellationToken);
            if (reserveSlot.IsFailure)
            {
                return Result.Failure<AttendanceResponse>(reserveSlot.Error);
            }

            attendance = Attendance.CheckInCardioOnlyOnReservePlace(memberId, planId, reserveSlot.Value, now);
        }

        db.Attendances.Add(attendance);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == AttendanceConstraints.OneOpenPerLocker)
        {
            // Another desk gave out the same locker a moment earlier: the same answer as check-in's.
            return Result.Failure<AttendanceResponse>(AttendanceErrors.LockerTaken);
        }
        catch (UniqueConstraintException exception)
            when (exception.ConstraintName is AttendanceConstraints.OneOpenPerMember or AttendanceConstraints.OneOpenPerReserveSlot)
        {
            return Result.Failure<AttendanceResponse>(AttendanceErrors.ChangedConcurrently);
        }

        // A cardio-only visit is a visit too (BUSINESS_RULES.md §10 The welcome back).
        await welcomeBacks.QueueIfFirstVisitAsync(attendance.Id, cancellationToken);

        // Shown at the desk the same way as after an ordinary check-in (BUSINESS_RULES.md §7):
        // money owed never blocks coming in.
        var debt = await MemberDebt.GetTotalAsync(db, memberId, cancellationToken);

        return AttendanceResponse.From(attendance, lockerNumber, serviceCharges: [], debt);
    }
}
