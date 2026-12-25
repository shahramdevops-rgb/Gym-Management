using Gym.Domain.Coaching;
using Gym.Domain.Common;

namespace Gym.Domain.Bookings;

/// <summary>
/// The weekly sessions a student picked themselves, for their trainer to confirm (BUSINESS_RULES.md
/// §15 <i>The student picks their sessions</i>, task 15.6d): one fixed program for the rest of the
/// coaching period. Confirmed, it becomes the student's <see cref="FixedSchedule"/> from that moment
/// to the period's last day, as if the trainer had saved it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only a student the trainer allowed</b> (<see cref="TrainerLink.SelfPickPerWeek"/>), at most
/// that many sessions a week and one a day. Which sessions are offered (the weekly pattern's, never
/// a VIP one) and whether they have room is read by the caller from the timetable.
/// </para>
/// <para>
/// <b>It holds its places while it waits</b> (decided by the developer, 1405/09/26, task 15.6g):
/// <see cref="BookingRules.WaitingPlaces"/> works them out from the waiting picks on each read, so
/// closing it, however it closes, frees them.
/// </para>
/// <para>
/// <b>One waiting per link</b>, held by a partial unique index too: a new pick replaces it. A request
/// never comes back to <see cref="ScheduleRequestStatus.Waiting"/>, and is kept, never deleted.
/// </para>
/// </remarks>
public sealed class ScheduleRequest : Entity
{
    private readonly List<ScheduleRequestSlot> _slots = [];

    // For EF Core.
    private ScheduleRequest()
    {
    }

    /// <summary>The trainer and student's link it was sent under.</summary>
    public Guid LinkId { get; private set; }

    public Guid TrainerId { get; private set; }

    public Guid MemberId { get; private set; }

    /// <summary>The gym's day it was sent on: the trainer's SMS is one a day per member and trainer.</summary>
    public DateOnly RequestedOn { get; private set; }

    public ScheduleRequestStatus Status { get; private set; }

    /// <summary>The gym's day the trainer confirmed or declined it; <c>null</c> while it waits and for every other outcome.</summary>
    public DateOnly? AnsweredOn { get; private set; }

    public IReadOnlyList<ScheduleRequestSlot> Slots => _slots;

    /// <summary>Postgres <c>xmin</c>: the second of two changes at once fails instead of overwriting.</summary>
    public uint Version { get; private set; }

    public bool IsWaiting => Status == ScheduleRequestStatus.Waiting;

    /// <summary>
    /// The student of <paramref name="link"/> sends the weekly sessions they picked. Needs the link's
    /// periods loaded.
    /// </summary>
    /// <param name="today">The gym's today.</param>
    public static Result<ScheduleRequest> Create(TrainerLink link, IReadOnlyCollection<WeeklySlot> slots, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(slots);

        if (!link.IsOpen)
        {
            return Result.Failure<ScheduleRequest>(BookingErrors.NotAStudent);
        }

        if (link.SelfPickPerWeek is not { } perWeek)
        {
            return Result.Failure<ScheduleRequest>(BookingErrors.SelfPickNotAllowed);
        }

        if (!BookingRules.PeriodRuns(link.PeriodEndsOn, today))
        {
            return Result.Failure<ScheduleRequest>(BookingErrors.PeriodOver);
        }

        var checkedSlots = BookingRules.CheckSelfPick(slots, perWeek);
        if (checkedSlots.IsFailure)
        {
            return Result.Failure<ScheduleRequest>(checkedSlots.Error);
        }

        var request = new ScheduleRequest
        {
            LinkId = link.Id,
            TrainerId = link.TrainerId,
            MemberId = link.MemberId,
            RequestedOn = today,
            Status = ScheduleRequestStatus.Waiting,
        };
        request._slots.AddRange(slots.Select(slot => ScheduleRequestSlot.For(request.Id, slot)));

        return request;
    }

    /// <summary>The weekly sessions picked, as a fixed schedule's.</summary>
    public IReadOnlyList<WeeklySlot> WeeklySlots() => _slots.Select(slot => slot.ToWeekly()).ToList();

    /// <summary>The trainer confirmed it. Saving it as the student's program is the caller's.</summary>
    /// <param name="today">The gym's today.</param>
    public Result Accept(DateOnly today) => Answer(ScheduleRequestStatus.Accepted, today);

    /// <param name="today">The gym's today.</param>
    public Result Decline(DateOnly today) => Answer(ScheduleRequestStatus.Declined, today);

    /// <summary>The student takes it back («لغو درخواست»).</summary>
    public Result Cancel() => Close(ScheduleRequestStatus.Cancelled);

    /// <summary>
    /// Closed while it waited, by something other than an answer: <see cref="ScheduleRequestStatus.Replaced"/>,
    /// <see cref="ScheduleRequestStatus.Superseded"/>, <see cref="ScheduleRequestStatus.PermissionStopped"/>
    /// or <see cref="ScheduleRequestStatus.LinkEnded"/>.
    /// </summary>
    public Result CloseAs(ScheduleRequestStatus outcome)
    {
        if (outcome is not (ScheduleRequestStatus.Replaced or ScheduleRequestStatus.Superseded
            or ScheduleRequestStatus.PermissionStopped or ScheduleRequestStatus.LinkEnded))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not a way a pick is closed without an answer.");
        }

        return Close(outcome);
    }

    private Result Answer(ScheduleRequestStatus answer, DateOnly today)
    {
        var closed = Close(answer);
        if (closed.IsSuccess)
        {
            // A clock that went back would answer it before it was sent; the database refuses that too.
            AnsweredOn = today < RequestedOn ? RequestedOn : today;
        }

        return closed;
    }

    private Result Close(ScheduleRequestStatus outcome)
    {
        if (!IsWaiting)
        {
            return Result.Failure(BookingErrors.ScheduleRequestNotWaiting);
        }

        Status = outcome;

        return Result.Success();
    }
}
