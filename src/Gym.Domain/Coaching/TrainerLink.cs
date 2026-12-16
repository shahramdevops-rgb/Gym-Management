using Gym.Domain.Common;

namespace Gym.Domain.Coaching;

/// <summary>
/// A member being a trainer's student, from the day the trainer accepted to the day it ended
/// (BUSINESS_RULES.md §15 <i>A member and their trainer</i>). Kept after it ends, so the history of
/// who trained whom stays.
/// </summary>
/// <remarks>
/// <b>The trainer sees the member only while it is open.</b> A link ends on the gym's today, never
/// later, so a former trainer stops seeing the member that same day. A member has one open link at
/// most, held by a partial unique index too.
/// </remarks>
public sealed class TrainerLink : Entity
{
    private readonly List<CoachingPeriod> _periods = [];

    // For EF Core.
    private TrainerLink()
    {
    }

    public Guid MemberId { get; private set; }

    public Guid TrainerId { get; private set; }

    /// <summary>The request the trainer accepted.</summary>
    public Guid RequestId { get; private set; }

    public DateOnly StartedOn { get; private set; }

    /// <summary><c>null</c> while the member is the trainer's student.</summary>
    public DateOnly? EndedOn { get; private set; }

    /// <summary><c>null</c> while open.</summary>
    public TrainerLinkEndReason? EndReason { get; private set; }

    /// <summary>
    /// A moment (UTC): when the side told of the end pressed «دیدم» on it (task 15.4d), the member
    /// when the trainer ended it, the trainer when the member did; <c>null</c> until then, and always
    /// for an end nobody is told of (<see cref="CoachingNews.TellsMember"/>,
    /// <see cref="CoachingNews.TellsTrainer"/>).
    /// </summary>
    public DateTimeOffset? EndSeenAt { get; private set; }

    /// <summary>Postgres <c>xmin</c>: the second of two changes at once fails instead of overwriting.</summary>
    public uint Version { get; private set; }

    /// <summary>The fewest sessions a week the trainer may let a student pick (15.6d).</summary>
    public const int MinSelfPickPerWeek = 1;

    /// <summary>
    /// The most: one a day, every day of the week (BUSINESS_RULES.md §15 <i>The student picks their
    /// sessions</i>, proposed by Claude and accepted, 1405/09/25).
    /// </summary>
    public const int MaxSelfPickPerWeek = 7;

    /// <summary>
    /// «برنامه‌چینی شاگرد» (15.6d): how many sessions a week this student may pick themselves from
    /// the trainer's weekly pattern, for the trainer to confirm; <c>null</c> while the trainer has not
    /// allowed it. Allowed one student at a time (decided by the developer, 1405/09/25).
    /// </summary>
    public int? SelfPickPerWeek { get; private set; }

    /// <summary>
    /// The gym's day the trainer moved this inactive student to «شاگردان قبلی» (15.7s), the ones they
    /// feel will not renew; <c>null</c> while they are not there. Only the trainer's own sorting: the
    /// link stays open and the member is told nothing (BUSINESS_RULES.md §15 <i>Past students</i>).
    /// </summary>
    public DateOnly? MovedToPastOn { get; private set; }

    /// <summary>Whether the student is in «شاگردان قبلی» (15.7s).</summary>
    public bool IsPast => MovedToPastOn is not null;

    /// <summary>
    /// The coaching periods (15.7h), in the order given. Empty for a link made before 15.7h whose
    /// trainer has not typed the days left yet. Loaded only when included.
    /// </summary>
    public IReadOnlyList<CoachingPeriod> Periods => _periods;

    /// <summary>
    /// The last day of the last period; <c>null</c> while the link has none (made before 15.7h).
    /// Read only with <see cref="Periods"/> loaded.
    /// </summary>
    public DateOnly? PeriodEndsOn => _periods.Count == 0 ? null : _periods.Max(period => period.EndsOn);

    public bool IsOpen => EndedOn is null;

    /// <summary>
    /// Whether the student was an inactive one on <paramref name="day"/> (BUSINESS_RULES.md §15
    /// <i>«شاگردان من» in two parts</i>): a period had ended before that day and none held it, so the
    /// coaching was over and not renewed yet. A link with no period (made before 15.7h, days left not
    /// typed) is active, and so is a day before its first period, as «شاگردان من» shows them. Read
    /// with <see cref="Periods"/> loaded. For the day page's «آمدند، بدون سانس» (15.7q), which reads
    /// each day as it was.
    /// </summary>
    public bool IsInactiveOn(DateOnly day) =>
        _periods.Any(period => period.EndsOn < day)
        && !_periods.Any(period => period.StartsOn <= day && day <= period.EndsOn);

    /// <summary>The link starts today with its first period of <paramref name="days"/> days, already checked by the caller.</summary>
    internal static TrainerLink Start(Guid memberId, Guid trainerId, Guid requestId, DateOnly today, int days)
    {
        var link = new TrainerLink { MemberId = memberId, TrainerId = trainerId, RequestId = requestId, StartedOn = today };
        link._periods.Add(CoachingPeriod.Of(link.Id, today, days));

        return link;
    }

    /// <summary>
    /// «تمدید»: a new period of <paramref name="days"/> days right after the last one, or from today
    /// when it is over, so no day is lost. For a link made before 15.7h, the days left from today,
    /// as few as <see cref="CoachingPeriod.MinDaysLeft"/>. Needs <see cref="Periods"/> loaded.
    /// </summary>
    /// <param name="today">The gym's today.</param>
    public Result<CoachingPeriod> Renew(int days, DateOnly today)
    {
        if (!IsOpen)
        {
            return Result.Failure<CoachingPeriod>(CoachingErrors.LinkAlreadyEnded);
        }

        var minDays = _periods.Count == 0 ? CoachingPeriod.MinDaysLeft : CoachingPeriod.MinDays;
        if (!CoachingPeriod.IsAllowed(days, minDays))
        {
            return Result.Failure<CoachingPeriod>(CoachingErrors.PeriodDaysOutOfRange);
        }

        var startsOn = PeriodEndsOn is { } lastDay && lastDay >= today ? lastDay.AddDays(1) : today;
        var period = CoachingPeriod.Of(Id, startsOn, days);
        _periods.Add(period);

        // A renewed student is active again, so «شاگردان قبلی» no longer holds them (15.7s).
        MovedToPastOn = null;

        return period;
    }

    /// <summary>
    /// «ویرایش دوره» (15.7k): the coaching's last day becomes today + <paramref name="daysLeft"/> − 1,
    /// earlier or later than now, so the trainer can always correct a mistake (BUSINESS_RULES.md §15
    /// <i>The coaching period</i>). Only while it runs: a link with no period, or one that is over,
    /// fails. Needs <see cref="Periods"/> loaded.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Earlier:</b> the periods that start after the new last day go, and the one it falls in ends
    /// on it. The new last day is today or later, so no day already past changes.
    /// </para>
    /// <para>
    /// <b>Later:</b> the last period runs on to the new last day, up to its own <see
    /// cref="CoachingPeriod.MaxDays"/>; the days past that are a new period right after it, which the
    /// table's check (at most 84 days a period) allows. It starts after today, so one is enough.
    /// </para>
    /// </remarks>
    /// <param name="today">The gym's today.</param>
    public Result SetDaysLeft(int daysLeft, DateOnly today)
    {
        if (!IsOpen)
        {
            return Result.Failure(CoachingErrors.LinkAlreadyEnded);
        }

        if (PeriodEndsOn is not { } lastDay || lastDay < today)
        {
            return Result.Failure(CoachingErrors.PeriodNotRunning);
        }

        if (!CoachingPeriod.IsAllowed(daysLeft, CoachingPeriod.MinDaysLeft))
        {
            return Result.Failure(CoachingErrors.PeriodDaysOutOfRange);
        }

        var newLastDay = today.AddDays(daysLeft - 1);
        if (newLastDay < lastDay)
        {
            // A period taken out of the list is an orphan, which EF Core deletes on save.
            _periods.RemoveAll(period => period.StartsOn > newLastDay);
            foreach (var period in _periods.Where(period => period.EndsOn > newLastDay))
            {
                period.EndOn(newLastDay);
            }
        }
        else if (newLastDay > lastDay)
        {
            var last = _periods.MaxBy(period => period.EndsOn)!;
            if (newLastDay <= last.LatestEnd)
            {
                last.EndOn(newLastDay);
            }
            else
            {
                last.EndOn(last.LatestEnd);
                var startsOn = last.LatestEnd.AddDays(1);
                _periods.Add(CoachingPeriod.Of(Id, startsOn, newLastDay.DayNumber - startsOn.DayNumber + 1));
            }
        }

        return Result.Success();
    }

    /// <param name="today">The gym's today: the link ends on it.</param>
    public Result End(DateOnly today, TrainerLinkEndReason reason)
    {
        if (!IsOpen)
        {
            return Result.Failure(CoachingErrors.LinkAlreadyEnded);
        }

        // A clock that went back would end a link before it began; the database refuses that too.
        EndedOn = today < StartedOn ? StartedOn : today;
        EndReason = reason;

        return Result.Success();
    }

    /// <summary>
    /// The trainer lets the student pick up to <paramref name="perWeek"/> sessions a week themselves
    /// (15.6d), or changes that number. Only with a coaching period: the program the student picks
    /// runs to its last day, so a link from before the periods gets its days left first. Needs
    /// <see cref="Periods"/> loaded.
    /// </summary>
    public Result AllowSelfPick(int perWeek)
    {
        if (!IsOpen)
        {
            return Result.Failure(CoachingErrors.LinkAlreadyEnded);
        }

        if (perWeek is < MinSelfPickPerWeek or > MaxSelfPickPerWeek)
        {
            return Result.Failure(CoachingErrors.SelfPickPerWeekOutOfRange);
        }

        if (_periods.Count == 0)
        {
            return Result.Failure(CoachingErrors.SelfPickNeedsPeriod);
        }

        SelfPickPerWeek = perWeek;

        return Result.Success();
    }

    /// <summary>
    /// «به قبلی‌ها» (15.7s): the trainer moves an inactive student to «شاگردان قبلی». Only one whose
    /// period is over and was not renewed (<see cref="IsInactiveOn"/>); one already there stays as
    /// they were, keeping the first day. Needs <see cref="Periods"/> loaded.
    /// </summary>
    /// <param name="today">The gym's today.</param>
    public Result MoveToPast(DateOnly today)
    {
        if (!IsOpen)
        {
            return Result.Failure(CoachingErrors.LinkAlreadyEnded);
        }

        if (!IsInactiveOn(today))
        {
            return Result.Failure(CoachingErrors.StudentNotInactive);
        }

        // Inactive means a period ended before today, so today is after the link began; the database
        // holds that too.
        MovedToPastOn ??= today;

        return Result.Success();
    }

    /// <summary>
    /// «بازگرداندن» (15.7s): the trainer takes the student out of «شاگردان قبلی», back to «شاگردان
    /// غیرفعال». One not there stays as they are.
    /// </summary>
    public Result BringBack()
    {
        if (!IsOpen)
        {
            return Result.Failure(CoachingErrors.LinkAlreadyEnded);
        }

        MovedToPastOn = null;

        return Result.Success();
    }

    /// <summary>The trainer takes the permission back; a pick waiting for them is the caller's to close.</summary>
    public void StopSelfPick() => SelfPickPerWeek = null;

    /// <summary>The side told of the end pressed «دیدم» (task 15.4d). A second press keeps the first moment.</summary>
    /// <exception cref="InvalidOperationException">The link is still open.</exception>
    public void MarkEndSeen(DateTimeOffset now)
    {
        if (IsOpen)
        {
            throw new InvalidOperationException("Only an ended link has an end to see.");
        }

        EndSeenAt ??= now;
    }
}
