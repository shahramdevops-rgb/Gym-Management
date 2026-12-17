namespace Gym.Domain.Common;

/// <summary>
/// A Jalali month, such as Azar 1405: the month the trainer's «برترهای ماه» reads (BUSINESS_RULES.md
/// §15 <i>The month's top students</i>, task 15.7t). Only a way to name a range of Gregorian dates:
/// everything stored stays Gregorian (CLAUDE.md), and a row that keeps a month keeps its two numbers.
/// </summary>
public readonly record struct JalaliMonth : IComparable<JalaliMonth>
{
    /// <summary>The earliest year a screen may ask for: far before the gym's first record.</summary>
    public const int MinYear = 1300;

    /// <summary>The latest year a screen may ask for.</summary>
    public const int MaxYear = 1499;

    public JalaliMonth(int year, int month)
    {
        if (!IsValid(year, month))
        {
            throw new ArgumentOutOfRangeException(nameof(month), $"{year}/{month} is not a Jalali month this system reads.");
        }

        Year = year;
        Month = month;
    }

    public int Year { get; }

    /// <summary>1 (Farvardin) to 12 (Esfand).</summary>
    public int Month { get; }

    /// <summary>The month's first day, in the Gregorian calendar.</summary>
    public DateOnly FirstDay => JalaliCalendar.ToDate(Year, Month, 1);

    /// <summary>The month's last day: the 31st, the 30th, or Esfand's 29th or 30th.</summary>
    public DateOnly LastDay => Next().FirstDay.AddDays(-1);

    /// <summary>Whether <paramref name="year"/> and <paramref name="month"/> name a month this system reads.</summary>
    public static bool IsValid(int year, int month) =>
        year is >= MinYear and <= MaxYear && month is >= 1 and <= JalaliCalendar.Esfand;

    /// <summary>The Jalali month <paramref name="date"/> falls in.</summary>
    public static JalaliMonth Of(DateOnly date)
    {
        var (year, month, _) = JalaliCalendar.Parts(date);

        return new JalaliMonth(year, month);
    }

    /// <summary>The month before: Esfand of the year before after Farvardin.</summary>
    public JalaliMonth Previous() => Month == 1 ? new JalaliMonth(Year - 1, JalaliCalendar.Esfand) : new JalaliMonth(Year, Month - 1);

    /// <summary>The month after: Farvardin of the next year after Esfand.</summary>
    public JalaliMonth Next() => Month == JalaliCalendar.Esfand ? new JalaliMonth(Year + 1, 1) : new JalaliMonth(Year, Month + 1);

    public int CompareTo(JalaliMonth other) => Year != other.Year ? Year.CompareTo(other.Year) : Month.CompareTo(other.Month);

    public static bool operator <(JalaliMonth left, JalaliMonth right) => left.CompareTo(right) < 0;

    public static bool operator >(JalaliMonth left, JalaliMonth right) => left.CompareTo(right) > 0;

    public static bool operator <=(JalaliMonth left, JalaliMonth right) => left.CompareTo(right) <= 0;

    public static bool operator >=(JalaliMonth left, JalaliMonth right) => left.CompareTo(right) >= 0;

    public override string ToString() => $"{Year}/{Month:00}";
}
