using Gym.Domain.Common;

namespace Gym.Domain.Coaching;

/// <summary>
/// A student told they were among their trainer's top three of a Jalali month (BUSINESS_RULES.md §15
/// <i>The month's top students</i>, task 15.7t): written by the nightly run once the month is over,
/// and shown on the member's home as a card with «دیدم».
/// </summary>
/// <remarks>
/// <b>Kept, not worked out again.</b> Attendance itself is never stored, so a check-in cancelled at
/// the desk later would change the month's order; what the student was told stays as it was, and the
/// trainer's «برترهای ماه» shows these rows for a month told. One row per trainer, month and student,
/// held by a unique index.
/// </remarks>
public sealed class MonthlyTopStudent : Entity
{
    // For EF Core.
    private MonthlyTopStudent()
    {
    }

    public Guid TrainerId { get; private set; }

    public Guid MemberId { get; private set; }

    /// <summary>The Jalali year of the month.</summary>
    public int Year { get; private set; }

    /// <summary>The Jalali month, 1 to 12.</summary>
    public int Month { get; private set; }

    /// <summary>1 to <see cref="TopStudents.Places"/>.</summary>
    public int Place { get; private set; }

    /// <summary>The sessions that counted.</summary>
    public int Sessions { get; private set; }

    /// <summary>Of them, those they came to early or on time.</summary>
    public int OnTime { get; private set; }

    /// <summary>Of them, those they did not come to that day at all.</summary>
    public int Absent { get; private set; }

    /// <summary>The gym's day the run told it: the card is shown from then, for <see cref="CoachingNews.ShownForDays"/> days at most.</summary>
    public DateOnly AnnouncedOn { get; private set; }

    /// <summary>A moment (UTC): when the member pressed «دیدم»; <c>null</c> until then.</summary>
    public DateTimeOffset? SeenAt { get; private set; }

    /// <summary>The share on time, in whole percents rounded down, as the card says it.</summary>
    public int Percent => TopStudents.Percent(OnTime, Sessions);

    public static MonthlyTopStudent Create(Guid trainerId, JalaliMonth month, RankedStudent student, DateOnly announcedOn)
    {
        ArgumentNullException.ThrowIfNull(student);
        if (trainerId == Guid.Empty)
        {
            throw new ArgumentException("A trainer is required.", nameof(trainerId));
        }

        if (student.MemberId == Guid.Empty)
        {
            throw new ArgumentException("A member is required.", nameof(student));
        }

        if (student.Place is < 1 or > TopStudents.Places)
        {
            throw new ArgumentOutOfRangeException(nameof(student), "Only the top three are told.");
        }

        if (announcedOn <= month.LastDay)
        {
            throw new ArgumentOutOfRangeException(nameof(announcedOn), "A month is told once it is over.");
        }

        return new MonthlyTopStudent
        {
            TrainerId = trainerId,
            MemberId = student.MemberId,
            Year = month.Year,
            Month = month.Month,
            Place = student.Place,
            Sessions = student.Sessions,
            OnTime = student.OnTime,
            Absent = student.Absent,
            AnnouncedOn = announcedOn,
        };
    }

    /// <summary>Whether the member's home still shows it on <paramref name="today"/>: not seen, and told within the last 30 days.</summary>
    public bool IsShownOn(DateOnly today) => SeenAt is null && CoachingNews.IsShown(AnnouncedOn, today);

    /// <summary>The member pressed «دیدم». A second press keeps the first moment.</summary>
    public void MarkSeen(DateTimeOffset now) => SeenAt ??= now;
}
