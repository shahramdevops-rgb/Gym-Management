using Gym.Application.Bookings.CheckStudentSchedule;
using Gym.Application.Bookings.SetStudentSchedule;
using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Bookings;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings.AcceptScheduleRequest;

/// <summary>
/// «تأیید»: the trainer confirms the program a student picked (BUSINESS_RULES.md §15 <i>The student
/// picks their sessions</i>, task 15.6d). It is saved exactly as the trainer's own «ذخیره برنامه»
/// would save it, from now to the coaching period's last day (within the timetable's 12 weeks):
/// whole, or not at all.
/// </summary>
/// <remarks>
/// <para>
/// <b>Answers like the check before a save.</b> A pick holds its places while it waits (15.6g), so a
/// late «تأیید» finds them. A date can still be full when something changed after it was sent, such
/// as a capacity lowered or a period made longer onto dates others had filled (BUSINESS_RULES.md
/// lists them): then nothing is kept, the pick still waits, and the answer names those dates
/// (<see cref="ScheduleCheckResponse.Full"/>), for the trainer to raise the capacity or decline it. An
/// empty list means it was confirmed.
/// </para>
/// <para>Under the coaching lock and the trainer's, in that order.</para>
/// </remarks>
public sealed class AcceptScheduleRequestHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<ScheduleCheckResponse>> Handle(Guid siteAccountId, Guid requestId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockCoachingAsync(cancellationToken);

        var trainer = await CoachingAccess.TrainerAsync(db, siteAccountId, cancellationToken);
        if (trainer.IsFailure)
        {
            return Result.Failure<ScheduleCheckResponse>(trainer.Error);
        }

        await db.LockTrainerAsync(trainer.Value.Id, cancellationToken);

        var request = await ScheduleRequests.OfTrainerAsync(db, trainer.Value.Id, requestId, cancellationToken);
        if (request is null)
        {
            return Result.Failure<ScheduleCheckResponse>(BookingErrors.ScheduleRequestNotFound);
        }

        if (!request.IsWaiting)
        {
            return Result.Failure<ScheduleCheckResponse>(BookingErrors.ScheduleRequestNotWaiting);
        }

        var periodEndsOn = await CoachingPeriods.EndsOnAsync(db, request.LinkId, cancellationToken);
        var today = calendar.Today();
        if (!BookingRules.PeriodRuns(periodEndsOn, today))
        {
            return Result.Failure<ScheduleCheckResponse>(BookingErrors.PeriodOver);
        }

        // A day with no date left before the end has nothing to save, so it is left out (1405/09/26);
        // with none left at all, the period is over as far as this pick goes.
        var endsOn = BookingRules.SelfPickEndsOn(periodEndsOn!.Value, today);
        var slots = BookingRules.WithDatesLeft(request.WeeklySlots(), today, endsOn)
            .Select(slot => new WeeklySlotItem(slot.Day, slot.Start, slot.End))
            .ToList();
        if (slots.Count == 0)
        {
            return Result.Failure<ScheduleCheckResponse>(BookingErrors.PeriodOver);
        }

        var program = new SetStudentScheduleCommand(today, endsOn, slots);
        var applied = await FixedScheduleChange.ApplyAsync(
            db, trainer.Value.Id, request.MemberId, program, today, calendar.TimeOfDay(), cancellationToken, confirming: request);
        if (applied.IsFailure)
        {
            return Result.Failure<ScheduleCheckResponse>(applied.Error);
        }

        var fit = applied.Value.Fit;

        // Not committed: the transaction rolls the program back as it closes, and the pick still waits.
        if (fit.Full.Count > 0)
        {
            return ScheduleCheckResponse.From(fit);
        }

        request.Accept(today);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ScheduleCheckResponse.From(fit);
    }
}
