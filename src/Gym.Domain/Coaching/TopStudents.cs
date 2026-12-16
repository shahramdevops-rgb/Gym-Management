using Gym.Domain.Bookings;
using Gym.Domain.Common;

namespace Gym.Domain.Coaching;

/// <summary>
/// «برترهای ماه» (BUSINESS_RULES.md §15 <i>The month's top students</i>, task 15.7t): a trainer's
/// three best students of a Jalali month, by the share of their sessions they came to on time.
/// Decided by the developer with Claude's plan, 1405/09/25.
/// </summary>
/// <remarks>
/// <para>
/// <b>What counts.</b> Only the sessions with this trainer. A session counts when the student came
/// to it (early, on time or late), came that day at another hour («خارج از سانس»), or did not come
/// at all (absent); it is on time when they came early or on time. Leave, a cancelled session and a
/// session not over yet count in neither: they are no one's fault. A session they had leave from
/// and came to anyway counts as it went, as their attendance shows it.
/// </para>
/// <para>
/// <b>The order.</b> The higher share first, then more sessions on time, then fewer absences.
/// Students equal in all three share a place, and the next one comes as many places lower (two
/// firsts, then a third), so more than three may be shown.
/// </para>
/// </remarks>
public static class TopStudents
{
    /// <summary>The places told: first, second and third.</summary>
    public const int Places = 3;

    /// <summary>
    /// The fewest sessions that count for a student to be ranked, so two sessions both on time do not
    /// make someone first (decided by the developer, 1405/09/25).
    /// </summary>
    public const int MinSessions = 8;

    /// <summary>
    /// The month just over is told to the students in the first this many days of the next month, by
    /// the nightly run; a month whose first days passed before the run (the release came later, or
    /// the server was down that long) is never told. Proposed by Claude while building, 1405/09/25.
    /// </summary>
    public const int AnnounceWithinDays = 7;

    /// <summary>The month the nightly run tells on <paramref name="today"/>: the one just over, while its next month is in its first days.</summary>
    public static JalaliMonth? MonthToAnnounce(DateOnly today)
    {
        var (_, _, day) = JalaliCalendar.Parts(today);

        return day <= AnnounceWithinDays ? JalaliMonth.Of(today).Previous() : null;
    }

    /// <summary>A student's month from the states of their sessions with the trainer.</summary>
    public static StudentMonth Count(Guid memberId, IEnumerable<SessionPresence> states)
    {
        ArgumentNullException.ThrowIfNull(states);

        var sessions = 0;
        var onTime = 0;
        var absent = 0;
        foreach (var state in states)
        {
            if (!Counts(state))
            {
                continue;
            }

            sessions++;
            if (state is SessionPresence.Early or SessionPresence.OnTime)
            {
                onTime++;
            }
            else if (state == SessionPresence.Absent)
            {
                absent++;
            }
        }

        return new StudentMonth(memberId, sessions, onTime, absent);
    }

    /// <summary>
    /// The students ranked first to third, best first; those with fewer than
    /// <see cref="MinSessions"/> sessions or none on time are left out. Two equal students share a
    /// place and are ordered by nothing more: the caller orders a place's students by name.
    /// </summary>
    public static IReadOnlyList<RankedStudent> Rank(IEnumerable<StudentMonth> students)
    {
        ArgumentNullException.ThrowIfNull(students);

        var ranked = students
            .Where(student => student.Sessions >= MinSessions && student.OnTime > 0)
            .ToList();

        return ranked
            .Select(student => new RankedStudent(
                student.MemberId,
                Place: 1 + ranked.Count(other => Better(other, student)),
                student.Sessions,
                student.OnTime,
                student.Absent))
            .Where(student => student.Place <= Places)
            .OrderBy(student => student.Place)
            .ToList();
    }

    /// <summary>The share on time, in whole percents, rounded down: 99.5% reads 99, never a 100 not earned.</summary>
    public static int Percent(int onTime, int sessions)
    {
        if (sessions <= 0 || onTime < 0 || onTime > sessions)
        {
            throw new ArgumentOutOfRangeException(nameof(onTime), "On time is 0 to the sessions, of at least one session.");
        }

        return onTime * 100 / sessions;
    }

    /// <summary>A session that counts: one the student was there to come to, whether they came or not.</summary>
    private static bool Counts(SessionPresence state) =>
        state.IsPresent() || state is SessionPresence.OutsideSession or SessionPresence.Absent;

    /// <summary>Whether <paramref name="one"/> is ranked above <paramref name="other"/>.</summary>
    private static bool Better(StudentMonth one, StudentMonth other)
    {
        // The shares compared exactly, without division: a/b > c/d when a·d > c·b.
        var share = ((long)one.OnTime * other.Sessions).CompareTo((long)other.OnTime * one.Sessions);
        if (share != 0)
        {
            return share > 0;
        }

        if (one.OnTime != other.OnTime)
        {
            return one.OnTime > other.OnTime;
        }

        return one.Absent < other.Absent;
    }
}

/// <summary>A student's month with the trainer: the sessions that count, those on time, those absent.</summary>
public sealed record StudentMonth(Guid MemberId, int Sessions, int OnTime, int Absent);

/// <summary>A student among the month's top three.</summary>
/// <param name="Place">1 to <see cref="TopStudents.Places"/>; two equal students share one.</param>
public sealed record RankedStudent(Guid MemberId, int Place, int Sessions, int OnTime, int Absent)
{
    /// <summary>The share of sessions on time, in whole percents rounded down.</summary>
    public int Percent => TopStudents.Percent(OnTime, Sessions);
}
