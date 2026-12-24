using Gym.Domain.Timetables;

namespace Gym.Domain.Tests.Timetables;

/// <summary>A trainer's hours at the gym, read from their weekly pattern (BUSINESS_RULES.md §15 <i>A trainer's card</i>).</summary>
public sealed class WeeklyHoursTests
{
    [Fact]
    public void Of_NoSessions_IsEmpty()
    {
        WeeklyHours.Of([]).ShouldBeEmpty();
    }

    [Fact]
    public void Of_SessionsThatTouch_AreOneStretch()
    {
        var day = WeeklyHours.Of([Session(DayOfWeek.Tuesday, 19, 22), Session(DayOfWeek.Tuesday, 16, 19)]).ShouldHaveSingleItem();

        day.Day.ShouldBe(DayOfWeek.Tuesday);
        day.Stretches.ShouldBe([Stretch(16, 22)]);
    }

    [Fact]
    public void Of_SessionsApart_StayApartInOrder()
    {
        var day = WeeklyHours.Of([Session(DayOfWeek.Wednesday, 19, 22), Session(DayOfWeek.Wednesday, 12, 15)]).ShouldHaveSingleItem();

        day.Stretches.ShouldBe([Stretch(12, 15), Stretch(19, 22)]);
    }

    [Fact]
    public void Of_ASessionInsideAnother_DoesNotShortenIt()
    {
        var day = WeeklyHours.Of([Session(DayOfWeek.Sunday, 15, 21), Session(DayOfWeek.Sunday, 16, 18)]).ShouldHaveSingleItem();

        day.Stretches.ShouldBe([Stretch(15, 21)]);
    }

    [Fact]
    public void Of_SeveralDays_StartsOnSaturday()
    {
        var days = WeeklyHours.Of(
        [
            Session(DayOfWeek.Friday, 10, 12),
            Session(DayOfWeek.Sunday, 10, 12),
            Session(DayOfWeek.Saturday, 10, 12),
        ]);

        days.Select(day => day.Day).ShouldBe([DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Friday]);
    }

    private static WeeklySession Session(DayOfWeek day, int from, int to) => new(day, new TimeOnly(from, 0), new TimeOnly(to, 0), Capacity: 5);

    private static HoursStretch Stretch(int from, int to) => new(new TimeOnly(from, 0), new TimeOnly(to, 0));
}
