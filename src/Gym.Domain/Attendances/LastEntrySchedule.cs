using Gym.Domain.Common;

namespace Gym.Domain.Attendances;

/// <summary>
/// The last entry of each day of the week (BUSINESS_RULES.md §7 <i>Last entry</i>, roadmap 6.5.40):
/// after that day's time, nobody comes in until midnight, while everything else at the desk stays
/// open. The Owner sets the seven times on the settings screen.
/// </summary>
/// <remarks>
/// <para>
/// <b>One row.</b> Like the price list, there is exactly one, seeded by the migration with
/// <see cref="TheId"/> and every day empty. A check constraint on the id makes the database refuse
/// a second one.
/// </para>
/// <para>
/// <b>An empty day has no limit.</b> That is how the gym worked before this rule, so the release
/// changes nothing until the Owner turns a day on.
/// </para>
/// <para>
/// <b>The time itself still lets people in.</b> With 21:00, a check-in at 21:00 (any second of that
/// minute) is recorded and one at 21:01 is refused: the Owner wrote «آخرین ورود ساعت ۲۱»,
/// and 21:00 is that last entry.
/// </para>
/// </remarks>
public sealed class LastEntrySchedule : Entity
{
    /// <summary>The time boxes start at 12:00 (decided by the developer, 1405/09/23).</summary>
    public static readonly TimeOnly Earliest = new(12, 0);

    /// <summary>The hour boxes end at 22, so the latest time is 22:55.</summary>
    public static readonly TimeOnly Latest = new(22, 55);

    /// <summary>Minutes are chosen in steps of five.</summary>
    public const int MinuteStep = 5;

    /// <summary>The id of the one row, seeded by the migration.</summary>
    public static readonly Guid TheId = new("8b2e4c71-5a3d-4f96-b0e8-2c7d9a1f6e53");

    // For EF Core. The row comes from the migration, so no code creates one.
    private LastEntrySchedule()
    {
    }

    public TimeOnly? Saturday { get; private set; }

    public TimeOnly? Sunday { get; private set; }

    public TimeOnly? Monday { get; private set; }

    public TimeOnly? Tuesday { get; private set; }

    public TimeOnly? Wednesday { get; private set; }

    public TimeOnly? Thursday { get; private set; }

    public TimeOnly? Friday { get; private set; }

    /// <summary>Postgres <c>xmin</c>, so a stale edit cannot overwrite a newer one.</summary>
    public uint Version { get; private set; }

    /// <summary>The last entry of <paramref name="day"/>, or <c>null</c> when that day has no limit.</summary>
    public TimeOnly? On(DayOfWeek day) => day switch
    {
        DayOfWeek.Saturday => Saturday,
        DayOfWeek.Sunday => Sunday,
        DayOfWeek.Monday => Monday,
        DayOfWeek.Tuesday => Tuesday,
        DayOfWeek.Wednesday => Wednesday,
        DayOfWeek.Thursday => Thursday,
        DayOfWeek.Friday => Friday,
        _ => throw new ArgumentOutOfRangeException(nameof(day), day, "Not a day of the week."),
    };

    /// <summary>
    /// Sets all seven days together, as the settings form sends them. A day left <c>null</c> has
    /// no limit. One bad time refuses the whole edit, so nothing is half saved.
    /// </summary>
    public Result Update(LastEntryTimes times)
    {
        ArgumentNullException.ThrowIfNull(times);

        foreach (var time in times.All())
        {
            if (time is { } given && CheckTime(given) is { } error)
            {
                return Result.Failure(error);
            }
        }

        Saturday = times.Saturday;
        Sunday = times.Sunday;
        Monday = times.Monday;
        Tuesday = times.Tuesday;
        Wednesday = times.Wednesday;
        Thursday = times.Thursday;
        Friday = times.Friday;

        return Result.Success();
    }

    /// <summary>
    /// Whether someone may come in at <paramref name="timeOfDay"/> on <paramref name="day"/>, both
    /// on the gym's clock. Refused only after that day's last entry; a day with none is always open.
    /// </summary>
    public Result EnsureEntryOpen(DayOfWeek day, TimeOnly timeOfDay)
    {
        if (On(day) is not { } lastEntry)
        {
            return Result.Success();
        }

        // Compared by the minute: every second of 21:00 is still 21:00.
        var minute = new TimeOnly(timeOfDay.Hour, timeOfDay.Minute);

        return minute > lastEntry ? Result.Failure(AttendanceErrors.AfterLastEntry) : Result.Success();
    }

    /// <summary>
    /// The rule every time follows: from <see cref="Earliest"/> to <see cref="Latest"/>, on a
    /// five-minute step, with no seconds. Also used by the Application validator, so the form hears
    /// the same answer as the entity.
    /// </summary>
    public static Error? CheckTime(TimeOnly time)
    {
        if (time < Earliest || time > Latest)
        {
            return LastEntryErrors.TimeOutOfRange;
        }

        var onTheMinute = time.Ticks % TimeSpan.TicksPerMinute == 0;

        return onTheMinute && time.Minute % MinuteStep == 0 ? null : LastEntryErrors.TimeNotOnStep;
    }
}

/// <summary>The seven times the settings form sends, Saturday first as the Persian week starts.</summary>
public sealed record LastEntryTimes(
    TimeOnly? Saturday,
    TimeOnly? Sunday,
    TimeOnly? Monday,
    TimeOnly? Tuesday,
    TimeOnly? Wednesday,
    TimeOnly? Thursday,
    TimeOnly? Friday)
{
    public static readonly LastEntryTimes None = new(null, null, null, null, null, null, null);

    public IEnumerable<TimeOnly?> All() => [Saturday, Sunday, Monday, Tuesday, Wednesday, Thursday, Friday];
}
