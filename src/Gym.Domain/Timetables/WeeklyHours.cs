namespace Gym.Domain.Timetables;

/// <summary>
/// When a trainer is at the gym in a week (BUSINESS_RULES.md §15 <i>A trainer's card</i>), read from
/// their weekly pattern's sessions: sessions that touch or overlap are one stretch, so 16:00–19:00 and
/// 19:00–22:00 read «۱۶:۰۰ تا ۲۲:۰۰».
/// </summary>
public static class WeeklyHours
{
    /// <summary>The days that have a session, Saturday first as the gym's week, each with its stretches in order.</summary>
    public static IReadOnlyList<DayHours> Of(IEnumerable<WeeklySession> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);

        return
        [
            .. sessions
                .GroupBy(session => session.Day)
                .OrderBy(day => DaysAfterSaturday(day.Key))
                .Select(day => new DayHours(day.Key, Joined(day))),
        ];
    }

    private static List<HoursStretch> Joined(IEnumerable<WeeklySession> sessions)
    {
        var stretches = new List<HoursStretch>();
        foreach (var session in sessions.OrderBy(session => session.Start).ThenBy(session => session.End))
        {
            if (stretches.Count > 0 && session.Start <= stretches[^1].End)
            {
                var last = stretches[^1];
                stretches[^1] = last with { End = session.End > last.End ? session.End : last.End };
            }
            else
            {
                stretches.Add(new HoursStretch(session.Start, session.End));
            }
        }

        return stretches;
    }

    // DayOfWeek counts from Sunday; the gym's week starts on Saturday.
    private static int DaysAfterSaturday(DayOfWeek day) => ((int)day + 1) % 7;
}

public sealed record DayHours(DayOfWeek Day, IReadOnlyList<HoursStretch> Stretches);

public sealed record HoursStretch(TimeOnly Start, TimeOnly End);
