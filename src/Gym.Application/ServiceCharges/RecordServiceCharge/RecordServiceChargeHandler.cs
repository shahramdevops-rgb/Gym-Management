using Gym.Application.Attendances;
using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Domain.Attendances;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.ServiceCharges.RecordServiceCharge;

/// <summary>
/// Puts an amount on something used during an open visit, a member's or a guest's — هوازی, or
/// آنالیز (BUSINESS_RULES.md §7 <i>Gym services</i>, <i>Sale at the desk</i>, <i>Guest visit</i>).
/// Front desk work, so both roles. The one-per-visit index covers هوازی only, so a visit may have
/// any number of آنالیز. A member's هوازی comes off their wallet by itself (§18 <i>By itself</i>).
/// </summary>
public sealed class RecordServiceChargeHandler(
    IAppDbContext db, IGymCalendar calendar, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result<ServiceChargeResponse>> Handle(
        Guid attendanceId, RecordServiceChargeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var attendance = await db.Attendances.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == attendanceId, cancellationToken);
        if (attendance is null)
        {
            return Result.Failure<ServiceChargeResponse>(AttendanceErrors.NotFound);
        }

        // BUSINESS_RULES.md §7: only an open visit. CheckedOutAt covers all three ways a visit
        // closes — the member checked out, the nightly job closed it, or the check-in was
        // cancelled — which is the same column the partial unique indexes filter on.
        if (attendance.CheckedOutAt is not null)
        {
            return Result.Failure<ServiceChargeResponse>(ServiceChargeErrors.VisitNotOpen);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Recording a service charge was called without an authenticated user.");

        // On a guest's visit the charge has no member: it is under the guest's name on the visit
        // (BUSINESS_RULES.md §7 Guest visit).
        var recorded = ServiceCharge.Record(
            attendance.MemberId, attendanceId, command.Kind, command.Amount, calendar.Today(), userId);
        if (recorded.IsFailure)
        {
            return Result.Failure<ServiceChargeResponse>(recorded.Error);
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        if (attendance.IsGuest && !await GuestVisitLock.TakeAndCheckOpenAsync(db, attendanceId, cancellationToken))
        {
            return Result.Failure<ServiceChargeResponse>(ServiceChargeErrors.VisitNotOpen);
        }

        var charge = recorded.Value;
        db.ServiceCharges.Add(charge);

        var paid = 0m;
        if (charge.MemberId is { } memberId && !command.LeaveWallet)
        {
            // Two things paid at once would both see the whole balance (§18).
            await db.LockMemberAsync(memberId, cancellationToken);
            paid = await AutomaticWallet.PayForAsync(
                db, memberId, new PaidItem(PaymentTargetKind.ServiceCharge, charge.Kind), charge.Id,
                charge.Amount, userId, time.GetUtcNow(), cancellationToken);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintException exception)
            when (exception.ConstraintName == ServiceChargeConstraints.OneLivePerVisitAndKind)
        {
            // BUSINESS_RULES.md §7: one live charge per visit per kind. Two desks recording at the
            // same moment is the only way past a check on a row that already exists, so the index
            // is what actually enforces it and this only translates its complaint.
            return Result.Failure<ServiceChargeResponse>(ServiceChargeErrors.AlreadyCharged);
        }

        return ServiceChargeResponse.From(charge, netPaid: paid, visitIsOpen: true);
    }
}
