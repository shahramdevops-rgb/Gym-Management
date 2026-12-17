namespace Gym.Application.Coaching.GetTopStudents;

/// <summary>
/// The trainer's «برترهای ماه» for one Jalali month (BUSINESS_RULES.md §15 <i>The month's top
/// students</i>, task 15.7t): first, second and third, those sharing a place together.
/// </summary>
/// <param name="Year">The Jalali year asked for.</param>
/// <param name="Month">The Jalali month asked for, 1 to 12.</param>
/// <param name="IsOver">
/// <c>false</c> for the month now: worked out up to today, and it may still change («تا امروز»).
/// </param>
/// <param name="Announced">
/// The nightly run told this month's students: the list is what they were told, as it was then.
/// </param>
/// <param name="Students">By place, then name; empty when no student had enough sessions.</param>
public sealed record TopStudentsResponse(
    int Year,
    int Month,
    bool IsOver,
    bool Announced,
    IReadOnlyList<TopStudentResponse> Students);

/// <param name="Place">1 to 3; two equal students share one.</param>
/// <param name="Sessions">The sessions with this trainer that counted.</param>
/// <param name="OnTime">Of them, those they came to early or on time.</param>
/// <param name="Percent">The share on time, in whole percents rounded down.</param>
/// <param name="IsStudent">Still the trainer's student now: only then does the name open their profile.</param>
public sealed record TopStudentResponse(
    Guid MemberId,
    string FullName,
    int Place,
    int Sessions,
    int OnTime,
    int Percent,
    bool IsStudent);
