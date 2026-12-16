using Gym.Domain.Coaching;
using Gym.Domain.Common;

namespace Gym.Domain.Tests.Coaching;

public sealed class MonthlyTopStudentTests
{
    private static readonly JalaliMonth Azar = new(1405, 9);

    /// <summary>1 Dey 1405, the first day after Azar.</summary>
    private static readonly DateOnly FirstOfDey = new(2026, 12, 22);

    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_AfterTheMonth_KeepsTheMonthPlaceAndCounts()
    {
        var student = new RankedStudent(Guid.NewGuid(), Place: 2, Sessions: 13, OnTime: 12, Absent: 1);

        var row = MonthlyTopStudent.Create(Guid.NewGuid(), Azar, student, FirstOfDey);

        (row.MemberId, row.Year, row.Month, row.Place).ShouldBe((student.MemberId, 1405, 9, 2));
        (row.Sessions, row.OnTime, row.Absent, row.Percent).ShouldBe((13, 12, 1, 92));
        row.AnnouncedOn.ShouldBe(FirstOfDey);
        row.SeenAt.ShouldBeNull();
    }

    [Fact]
    public void Create_OnTheMonthsLastDay_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            MonthlyTopStudent.Create(Guid.NewGuid(), Azar, First(), Azar.LastDay));
    }

    [Fact]
    public void Create_FourthPlace_Throws()
    {
        var fourth = new RankedStudent(Guid.NewGuid(), Place: 4, Sessions: 10, OnTime: 5, Absent: 0);

        Should.Throw<ArgumentOutOfRangeException>(() => MonthlyTopStudent.Create(Guid.NewGuid(), Azar, fourth, FirstOfDey));
    }

    [Fact]
    public void IsShownOn_Within30Days_IsShown()
    {
        var row = MonthlyTopStudent.Create(Guid.NewGuid(), Azar, First(), FirstOfDey);

        row.IsShownOn(FirstOfDey).ShouldBeTrue();
        row.IsShownOn(FirstOfDey.AddDays(CoachingNews.ShownForDays - 1)).ShouldBeTrue();
        row.IsShownOn(FirstOfDey.AddDays(CoachingNews.ShownForDays)).ShouldBeFalse();
    }

    [Fact]
    public void IsShownOn_Seen_IsNotShown()
    {
        var row = MonthlyTopStudent.Create(Guid.NewGuid(), Azar, First(), FirstOfDey);

        row.MarkSeen(Now);

        row.IsShownOn(FirstOfDey).ShouldBeFalse();
    }

    [Fact]
    public void MarkSeen_Twice_KeepsTheFirstMoment()
    {
        var row = MonthlyTopStudent.Create(Guid.NewGuid(), Azar, First(), FirstOfDey);

        row.MarkSeen(Now);
        row.MarkSeen(Now.AddHours(2));

        row.SeenAt.ShouldBe(Now);
    }

    private static RankedStudent First() => new(Guid.NewGuid(), Place: 1, Sessions: 12, OnTime: 12, Absent: 0);
}
