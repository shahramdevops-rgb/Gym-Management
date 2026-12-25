using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Notifications.SendScheduleRequestSms;
using Gym.Domain.Bookings;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings.RequestMySchedule;

/// <summary>
/// A student sends the weekly sessions they picked to their trainer (BUSINESS_RULES.md §15 <i>The
/// student picks their sessions</i>, task 15.6d). Only a student the trainer allowed, while the
/// coaching period runs: at most the trainer's number a week, one a day, only the weekly pattern's
/// sessions that are not VIP, and none with a date full. A pick still waiting is replaced. Their
/// program now stays as it is until the trainer confirms, and the pick holds its places until it
/// closes (15.6g).
/// </summary>
/// <remarks>
/// The trainer's SMS (its own switch) is asked for after the commit, as for a request to be a
/// trainer, so the job finds the pick.
/// </remarks>
public sealed class RequestMyScheduleHandler(IAppDbContext db, IGymCalendar calendar, ScheduleRequestSms scheduleRequestSms)
{
    public async Task<Result<MySessionsResponse>> Handle(Guid siteAccountId, RequestMyScheduleCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MySessionsResponse>(member.Error);
        }

        var memberId = member.Value.Id;
        var sent = await SendAsync(memberId, command, cancellationToken);
        if (sent.IsFailure)
        {
            return Result.Failure<MySessionsResponse>(sent.Error);
        }

        await scheduleRequestSms.QueueAsync(sent.Value, CancellationToken.None);

        return await MySessionsResponse.ForAsync(db, memberId, calendar.Today(), calendar.TimeOfDay(), cancellationToken);
    }

    /// <summary>Saves the pick in its own transaction; the id of the new request.</summary>
    private async Task<Result<Guid>> SendAsync(Guid memberId, RequestMyScheduleCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockCoachingAsync(cancellationToken);

        var link = await db.TrainerLinks.AsNoTracking()
            .Include(row => row.Periods)
            .SingleOrDefaultAsync(row => row.MemberId == memberId && row.EndedOn == null, cancellationToken);
        if (link is null)
        {
            return Result.Failure<Guid>(BookingErrors.NotAStudent);
        }

        await db.LockTrainerAsync(link.TrainerId, cancellationToken);

        var today = calendar.Today();
        var timeOfDay = calendar.TimeOfDay();
        var slots = command.Slots.Select(slot => new WeeklySlot(slot.Day, slot.Start, slot.End)).ToList();
        var created = ScheduleRequest.Create(link, slots, today);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        // Create checked the period runs.
        var endsOn = BookingRules.SelfPickEndsOn(link.PeriodEndsOn!.Value, today);
        var choices = (await StudentPicks.ChoicesAsync(db, link, endsOn, today, timeOfDay, cancellationToken))
            .ToDictionary(choice => choice.Slot);
        foreach (var slot in slots)
        {
            if (!choices.TryGetValue(slot, out var choice))
            {
                return Result.Failure<Guid>(BookingErrors.SelfPickNotOffered);
            }

            if (choice.Full)
            {
                return Result.Failure<Guid>(BookingErrors.SessionFull);
            }
        }

        // Saved before the new one: the index on waiting picks holds one per link at every write.
        await ScheduleRequests.CloseWaitingAsync(db, link.Id, ScheduleRequestStatus.Replaced, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        db.ScheduleRequests.Add(created.Value);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return created.Value.Id;
    }
}
