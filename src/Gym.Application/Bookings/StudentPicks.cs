using System.Text.Json.Serialization;

using Gym.Application.Common;
using Gym.Application.Timetables;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;

namespace Gym.Application.Bookings;

/// <summary>
/// «برنامه‌ات را بچین» on the member's «سانس‌های من» (BUSINESS_RULES.md §15 <i>The student picks
/// their sessions</i>, task 15.6d): shown only to a student their trainer allowed.
/// </summary>
/// <param name="PerWeek">How many sessions a week they may pick, one a day at most.</param>
/// <param name="PeriodOver">The coaching period is over: nothing is picked until the trainer renews it.</param>
/// <param name="EndsOn">
/// The last date of the program if the trainer confirmed it today: the period's last day, within the
/// timetable's 12 weeks; <c>null</c> while the period is over.
/// </param>
/// <param name="Choices">The weekly sessions to pick from, never a VIP one; empty while the period is over.</param>
/// <param name="Waiting">The pick waiting for the trainer; its places are held for the student until it closes (15.6g).</param>
/// <param name="Declined">The trainer declined the last pick, and no program was saved since: the student may pick again.</param>
public sealed record SelfPickResponse(
    int PerWeek,
    bool PeriodOver,
    DateOnly? EndsOn,
    IReadOnlyList<SelfPickChoiceResponse> Choices,
    ScheduleRequestResponse? Waiting,
    bool Declined);

/// <param name="Full">One of its dates has no room for the student: the program would not be saved whole.</param>
public sealed record SelfPickChoiceResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] DayOfWeek Day,
    TimeOnly Start,
    TimeOnly End,
    bool Full);

/// <summary>A student's pick (15.6d): the weekly sessions, and the gym's day it was sent on.</summary>
public sealed record ScheduleRequestResponse(Guid Id, DateOnly RequestedOn, IReadOnlyList<WeeklySlotResponse> Slots)
{
    internal static ScheduleRequestResponse From(ScheduleRequest request) =>
        new(
            request.Id,
            request.RequestedOn,
            request.Slots
                .OrderBy(slot => slot.Day).ThenBy(slot => slot.Start).ThenBy(slot => slot.End)
                .Select(slot => new WeeklySlotResponse(slot.Day, slot.Start, slot.End))
                .ToList());
}

/// <summary>What the student's side and the send share (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>).</summary>
internal static class StudentPicks
{
    /// <summary>
    /// The weekly sessions the student of <paramref name="link"/> may pick now for a program that
    /// runs to <paramref name="endsOn"/>: those of the weekly pattern saved last (the one the trainer
    /// edits), never a VIP one, each with whether one of its dates is full.
    /// </summary>
    public static async Task<IReadOnlyList<SelfPickChoice>> ChoicesAsync(
        IAppDbContext db, TrainerLink link, DateOnly endsOn, DateOnly today, TimeOnly timeOfDay, CancellationToken cancellationToken)
    {
        var timetable = await TrainerTimetable.DatesAsync(db, link.TrainerId, today, endsOn, cancellationToken);
        var pattern = timetable.Patterns.MaxBy(row => row.StartsOn);
        if (pattern is null)
        {
            return [];
        }

        var offered = pattern.Sessions
            .Where(session => !session.IsVip)
            .Select(session => new WeeklySlot(session.Day, session.Start, session.End));
        var places = await BookedPlaces.OfTrainerAsync(db, link.TrainerId, today, endsOn, cancellationToken);
        var waiting = await WaitingPlaces.OfTrainerAsync(db, link.TrainerId, today, endsOn, places, today, timeOfDay, cancellationToken);

        return BookingRules.SelfPickChoices(offered, link.MemberId, places, waiting, timetable.SessionsOn, today, endsOn, timeOfDay);
    }

    /// <summary>
    /// The member's card; <c>null</c> while their trainer has not allowed it. Needs the link's
    /// periods loaded.
    /// </summary>
    /// <param name="schedules">The link's fixed schedules that reach today: one saved after a decline hides it.</param>
    public static async Task<SelfPickResponse?> ForMemberAsync(
        IAppDbContext db,
        TrainerLink link,
        IReadOnlyCollection<FixedSchedule> schedules,
        DateOnly today,
        TimeOnly timeOfDay,
        CancellationToken cancellationToken)
    {
        if (link.SelfPickPerWeek is not { } perWeek)
        {
            return null;
        }

        var latest = await ScheduleRequests.LatestAsync(db, link.Id, cancellationToken);
        var waiting = latest is { IsWaiting: true } ? ScheduleRequestResponse.From(latest) : null;
        var declined = latest is { Status: ScheduleRequestStatus.Declined }
            && !schedules.Any(schedule => schedule.CreatedAt > (latest.UpdatedAt ?? latest.CreatedAt));

        if (link.PeriodEndsOn is not { } periodEndsOn || !BookingRules.PeriodRuns(periodEndsOn, today))
        {
            return new SelfPickResponse(perWeek, PeriodOver: true, EndsOn: null, [], waiting, declined);
        }

        var endsOn = BookingRules.SelfPickEndsOn(periodEndsOn, today);
        var choices = await ChoicesAsync(db, link, endsOn, today, timeOfDay, cancellationToken);

        return new SelfPickResponse(
            perWeek,
            PeriodOver: false,
            endsOn,
            choices.Select(choice => new SelfPickChoiceResponse(choice.Slot.Day, choice.Slot.Start, choice.Slot.End, choice.Full)).ToList(),
            waiting,
            declined);
    }
}
