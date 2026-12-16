using Gym.Domain.Common;

namespace Gym.Domain.Coaching;

/// <summary>
/// The nightly run told a month's top students (task 15.7t): one row per Jalali month, held by a
/// unique index, so the month is told once, even when no trainer had a student to rank. The
/// trainer's «برترهای ماه» reads the kept <see cref="MonthlyTopStudent"/> rows for such a month, and
/// works out any other month. When it ran is <see cref="Entity.CreatedAt"/>.
/// </summary>
public sealed class TopStudentsRun : Entity
{
    // For EF Core.
    private TopStudentsRun()
    {
    }

    /// <summary>The Jalali year of the month.</summary>
    public int Year { get; private set; }

    /// <summary>The Jalali month, 1 to 12.</summary>
    public int Month { get; private set; }

    public static TopStudentsRun Of(JalaliMonth month) => new() { Year = month.Year, Month = month.Month };
}
