using Gym.Domain.Attendances;

namespace Gym.Domain.Tests.Attendances;

/// <summary>BUSINESS_RULES.md §7 <i>Last entry</i> (roadmap 6.5.40).</summary>
public sealed class LastEntryScheduleTests
{
    private static readonly TimeOnly NinePm = new(21, 0);

    [Fact]
    public void NewSchedule_BeforeTheOwnerSetsIt_HasNoLimitOnAnyDay()
    {
        var schedule = Empty();

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            schedule.On(day).ShouldBeNull();
            schedule.EnsureEntryOpen(day, new TimeOnly(23, 59)).IsSuccess.ShouldBeTrue();
        }
    }

    [Fact]
    public void Update_SevenTimes_SetsEachDayToItsOwn()
    {
        var schedule = Empty();
        var times = new LastEntryTimes(
            new TimeOnly(12, 0), new TimeOnly(13, 5), new TimeOnly(14, 10), new TimeOnly(15, 15),
            new TimeOnly(16, 20), new TimeOnly(17, 25), new TimeOnly(22, 55));

        schedule.Update(times).IsSuccess.ShouldBeTrue();

        schedule.On(DayOfWeek.Saturday).ShouldBe(new TimeOnly(12, 0));
        schedule.On(DayOfWeek.Sunday).ShouldBe(new TimeOnly(13, 5));
        schedule.On(DayOfWeek.Monday).ShouldBe(new TimeOnly(14, 10));
        schedule.On(DayOfWeek.Tuesday).ShouldBe(new TimeOnly(15, 15));
        schedule.On(DayOfWeek.Wednesday).ShouldBe(new TimeOnly(16, 20));
        schedule.On(DayOfWeek.Thursday).ShouldBe(new TimeOnly(17, 25));
        schedule.On(DayOfWeek.Friday).ShouldBe(new TimeOnly(22, 55));
    }

    [Fact]
    public void Update_DayTurnedOff_ClearsItsTime()
    {
        var schedule = Empty();
        schedule.Update(Every(NinePm));

        schedule.Update(Every(NinePm) with { Friday = null }).IsSuccess.ShouldBeTrue();

        schedule.On(DayOfWeek.Friday).ShouldBeNull();
        schedule.On(DayOfWeek.Thursday).ShouldBe(NinePm);
    }

    [Theory]
    [InlineData(11, 55)]
    [InlineData(0, 0)]
    [InlineData(23, 0)]
    public void Update_TimeOutsideTwelveToTwentyTwoFiftyFive_FailsAndChangesNothing(int hour, int minute)
    {
        var schedule = Empty();
        schedule.Update(Every(NinePm));

        var result = schedule.Update(Every(NinePm) with { Monday = new TimeOnly(hour, minute) });

        result.Error.ShouldBe(LastEntryErrors.TimeOutOfRange);
        schedule.On(DayOfWeek.Monday).ShouldBe(NinePm);
    }

    [Theory]
    [InlineData(21, 3, 0)]
    [InlineData(21, 0, 30)]
    public void Update_TimeOffTheFiveMinuteStep_FailsWithTimeNotOnStep(int hour, int minute, int second)
    {
        var result = Empty().Update(LastEntryTimes.None with { Sunday = new TimeOnly(hour, minute, second) });

        result.Error.ShouldBe(LastEntryErrors.TimeNotOnStep);
    }

    [Theory]
    [InlineData(20, 59, 59)]
    [InlineData(21, 0, 0)]
    [InlineData(21, 0, 59)]
    public void EnsureEntryOpen_UpToAndDuringTheLastEntryMinute_LetsPeopleIn(int hour, int minute, int second)
    {
        var schedule = Empty();
        schedule.Update(Every(NinePm));

        schedule.EnsureEntryOpen(DayOfWeek.Saturday, new TimeOnly(hour, minute, second)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(21, 1)]
    [InlineData(23, 59)]
    public void EnsureEntryOpen_AfterTheLastEntry_FailsWithAfterLastEntry(int hour, int minute)
    {
        var schedule = Empty();
        schedule.Update(Every(NinePm));

        schedule.EnsureEntryOpen(DayOfWeek.Saturday, new TimeOnly(hour, minute)).Error
            .ShouldBe(AttendanceErrors.AfterLastEntry);
    }

    [Fact]
    public void EnsureEntryOpen_OnlyThatDaysTimeCounts()
    {
        // Saturday ends at 21:00; Sunday is off, so 22:00 on Sunday is still open.
        var schedule = Empty();
        schedule.Update(LastEntryTimes.None with { Saturday = NinePm });

        schedule.EnsureEntryOpen(DayOfWeek.Saturday, new TimeOnly(22, 0)).IsFailure.ShouldBeTrue();
        schedule.EnsureEntryOpen(DayOfWeek.Sunday, new TimeOnly(22, 0)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void EnsureEntryOpen_AfterMidnight_IsTheNextDaysRule()
    {
        // 00:30 on Sunday is before any last entry can be (12:00 at the earliest): the night after
        // Saturday's 21:00 is open again, as the gym worked before this rule.
        var schedule = Empty();
        schedule.Update(Every(NinePm));

        schedule.EnsureEntryOpen(DayOfWeek.Sunday, new TimeOnly(0, 30)).IsSuccess.ShouldBeTrue();
    }

    private static LastEntryTimes Every(TimeOnly time) => new(time, time, time, time, time, time, time);

    /// <summary>
    /// The one row the migration seeds. There is no public constructor, on purpose: nothing in the
    /// app ever creates one, so the test builds one the way EF Core does.
    /// </summary>
    private static LastEntrySchedule Empty() =>
        (LastEntrySchedule)Activator.CreateInstance(typeof(LastEntrySchedule), nonPublic: true)!;
}
