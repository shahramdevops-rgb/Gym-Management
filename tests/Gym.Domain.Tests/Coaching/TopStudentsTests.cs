using Gym.Domain.Bookings;
using Gym.Domain.Coaching;
using Gym.Domain.Common;

namespace Gym.Domain.Tests.Coaching;

/// <summary>«برترهای ماه» (BUSINESS_RULES.md §15 <i>The month's top students</i>, task 15.7t).</summary>
public sealed class TopStudentsTests
{
    // ---- What counts ----

    [Fact]
    public void Count_EachState_CountsAsTheTableSays()
    {
        // Early and on time are on time; late, outside the session and absent count but are not;
        // leave, cancelled and not yet count in neither.
        var month = TopStudents.Count(Guid.NewGuid(), [
            SessionPresence.Early,
            SessionPresence.OnTime,
            SessionPresence.Late,
            SessionPresence.OutsideSession,
            SessionPresence.Absent,
            SessionPresence.Leave,
            SessionPresence.Cancelled,
            SessionPresence.NotYet,
        ]);

        (month.Sessions, month.OnTime, month.Absent).ShouldBe((5, 2, 1));
    }

    [Fact]
    public void Count_NoSessions_IsZero()
    {
        var month = TopStudents.Count(Guid.NewGuid(), []);

        (month.Sessions, month.OnTime, month.Absent).ShouldBe((0, 0, 0));
    }

    // ---- The order ----

    [Fact]
    public void Rank_HigherShareFirst()
    {
        var a = Student(sessions: 10, onTime: 7);
        var b = Student(sessions: 10, onTime: 9);
        var c = Student(sessions: 10, onTime: 8);

        var ranked = TopStudents.Rank([a, b, c]);

        ranked.Select(row => (row.MemberId, row.Place)).ShouldBe([(b.MemberId, 1), (c.MemberId, 2), (a.MemberId, 3)]);
    }

    [Fact]
    public void Rank_SharesComparedExactly_NotByTheRoundedPercent()
    {
        // Both read 66%, but 20 of 30 is more than 66 of 100.
        var less = Student(sessions: 100, onTime: 66);
        var more = Student(sessions: 30, onTime: 20);

        var ranked = TopStudents.Rank([less, more]);

        ranked.Select(row => (row.MemberId, row.Place, row.Percent)).ShouldBe([(more.MemberId, 1, 66), (less.MemberId, 2, 66)]);
    }

    [Fact]
    public void Rank_EqualShare_MoreSessionsOnTimeFirst()
    {
        var fewer = Student(sessions: 8, onTime: 8);
        var more = Student(sessions: 12, onTime: 12);

        var ranked = TopStudents.Rank([fewer, more]);

        ranked.Select(row => (row.MemberId, row.Place)).ShouldBe([(more.MemberId, 1), (fewer.MemberId, 2)]);
    }

    [Fact]
    public void Rank_EqualShareAndOnTime_FewerAbsencesFirst()
    {
        var twoAbsent = Student(sessions: 10, onTime: 8, absent: 2);
        var oneAbsent = Student(sessions: 10, onTime: 8, absent: 1);

        var ranked = TopStudents.Rank([twoAbsent, oneAbsent]);

        ranked.Select(row => (row.MemberId, row.Place)).ShouldBe([(oneAbsent.MemberId, 1), (twoAbsent.MemberId, 2)]);
    }

    [Fact]
    public void Rank_TwoEqualFirsts_ShareTheFirstPlaceAndTheNextIsThird()
    {
        var a = Student(sessions: 12, onTime: 12);
        var b = Student(sessions: 12, onTime: 12);
        var c = Student(sessions: 12, onTime: 10);
        var d = Student(sessions: 12, onTime: 9);

        var ranked = TopStudents.Rank([a, b, c, d]);

        ranked.Select(row => row.Place).ShouldBe([1, 1, 3]);
        ranked.Select(row => row.MemberId).ShouldBe([a.MemberId, b.MemberId, c.MemberId], ignoreOrder: true);
    }

    [Fact]
    public void Rank_ThreeEqualSeconds_AllShown()
    {
        var first = Student(sessions: 12, onTime: 12);
        var seconds = Enumerable.Range(0, 3).Select(_ => Student(sessions: 12, onTime: 10)).ToList();
        var fifth = Student(sessions: 12, onTime: 9);

        var ranked = TopStudents.Rank([first, .. seconds, fifth]);

        ranked.Select(row => row.Place).ShouldBe([1, 2, 2, 2]);
    }

    [Fact]
    public void Rank_FewerThanEightSessions_LeftOut()
    {
        var few = Student(sessions: TopStudents.MinSessions - 1, onTime: TopStudents.MinSessions - 1);
        var enough = Student(sessions: TopStudents.MinSessions, onTime: 4);

        var ranked = TopStudents.Rank([few, enough]);

        ranked.ShouldHaveSingleItem().ShouldBe(new RankedStudent(enough.MemberId, 1, 8, 4, 0));
    }

    [Fact]
    public void Rank_NoneOnTime_LeftOut()
    {
        // Nobody is told they were first with 0% on time.
        var ranked = TopStudents.Rank([Student(sessions: 10, onTime: 0, absent: 3)]);

        ranked.ShouldBeEmpty();
    }

    [Fact]
    public void Rank_NoStudents_IsEmpty()
    {
        TopStudents.Rank([]).ShouldBeEmpty();
    }

    [Fact]
    public void Percent_NotWhole_RoundsDown()
    {
        TopStudents.Percent(onTime: 199, sessions: 200).ShouldBe(99);
        TopStudents.Percent(onTime: 2, sessions: 3).ShouldBe(66);
        TopStudents.Percent(onTime: 8, sessions: 8).ShouldBe(100);
    }

    [Fact]
    public void Percent_NoSessions_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => TopStudents.Percent(onTime: 0, sessions: 0));
    }

    // ---- Which month is told ----

    [Theory]
    [InlineData(1405, 10, 1, 1405, 9)]
    [InlineData(1405, 10, 7, 1405, 9)]
    [InlineData(1406, 1, 3, 1405, 12)]
    public void MonthToAnnounce_FirstWeekOfAMonth_IsTheMonthBefore(int year, int month, int day, int toldYear, int toldMonth)
    {
        TopStudents.MonthToAnnounce(JalaliCalendar.ToDate(year, month, day)).ShouldBe(new JalaliMonth(toldYear, toldMonth));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(25)]
    public void MonthToAnnounce_AfterTheFirstWeek_IsNone(int day)
    {
        TopStudents.MonthToAnnounce(JalaliCalendar.ToDate(1405, 10, day)).ShouldBeNull();
    }

    private static StudentMonth Student(int sessions, int onTime, int absent = 0) => new(Guid.NewGuid(), sessions, onTime, absent);
}
