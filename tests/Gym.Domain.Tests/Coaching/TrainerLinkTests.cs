using Gym.Domain.Coaching;

namespace Gym.Domain.Tests.Coaching;

public sealed class TrainerLinkTests
{
    /// <summary>The gym's day the trainer accepted, named rather than read from a clock.</summary>
    private static readonly DateOnly StartedOn = new(2026, 10, 20);

    [Fact]
    public void End_Open_EndsTodayWithTheReason()
    {
        var link = Open();
        var today = StartedOn.AddDays(9);

        link.End(today, TrainerLinkEndReason.ByMember).IsSuccess.ShouldBeTrue();

        link.IsOpen.ShouldBeFalse();
        link.EndedOn.ShouldBe(today);
        link.EndReason.ShouldBe(TrainerLinkEndReason.ByMember);
    }

    [Fact]
    public void End_TheDayItStarted_Ends()
    {
        // Accepted and ended the same day: the former trainer stops seeing the member that day.
        var link = Open();

        link.End(StartedOn, TrainerLinkEndReason.ByTrainer).IsSuccess.ShouldBeTrue();

        link.EndedOn.ShouldBe(StartedOn);
    }

    [Fact]
    public void End_ClockBeforeItsStart_EndsOnItsStart()
    {
        var link = Open();

        link.End(StartedOn.AddDays(-1), TrainerLinkEndReason.TrainerStopped).IsSuccess.ShouldBeTrue();

        link.EndedOn.ShouldBe(StartedOn);
    }

    [Fact]
    public void End_AlreadyEnded_FailsAndKeepsTheFirstEnd()
    {
        var link = Open();
        var firstEnd = StartedOn.AddDays(2);
        link.End(firstEnd, TrainerLinkEndReason.NewTrainer).IsSuccess.ShouldBeTrue();

        link.End(StartedOn.AddDays(5), TrainerLinkEndReason.ByMember).Error.ShouldBe(CoachingErrors.LinkAlreadyEnded);

        link.EndedOn.ShouldBe(firstEnd);
        link.EndReason.ShouldBe(TrainerLinkEndReason.NewTrainer);
    }

    // ---- The end the other side is told of (15.4d) ----

    [Fact]
    public void End_Open_IsNotSeenYet()
    {
        var link = Open();

        link.End(StartedOn, TrainerLinkEndReason.ByTrainer).IsSuccess.ShouldBeTrue();

        link.EndSeenAt.ShouldBeNull();
    }

    [Fact]
    public void MarkEndSeen_Twice_KeepsTheFirstMoment()
    {
        var link = Open();
        link.End(StartedOn, TrainerLinkEndReason.ByMember).IsSuccess.ShouldBeTrue();
        var first = new DateTimeOffset(2026, 10, 21, 8, 0, 0, TimeSpan.Zero);

        link.MarkEndSeen(first);
        link.MarkEndSeen(first.AddHours(1));

        link.EndSeenAt.ShouldBe(first);
    }

    [Fact]
    public void MarkEndSeen_Open_Throws()
    {
        var link = Open();

        Should.Throw<InvalidOperationException>(() => link.MarkEndSeen(DateTimeOffset.UnixEpoch));
    }

    // ---- The student picks their sessions (15.6d) ----

    [Theory]
    [InlineData(TrainerLink.MinSelfPickPerWeek)]
    [InlineData(3)]
    [InlineData(TrainerLink.MaxSelfPickPerWeek)]
    public void AllowSelfPick_InRange_KeepsTheNumber(int perWeek)
    {
        var link = Open();

        link.AllowSelfPick(perWeek).IsSuccess.ShouldBeTrue();

        link.SelfPickPerWeek.ShouldBe(perWeek);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void AllowSelfPick_OutOfRange_FailsAndKeepsTheOld(int perWeek)
    {
        var link = Open();
        link.AllowSelfPick(2).IsSuccess.ShouldBeTrue();

        link.AllowSelfPick(perWeek).Error.ShouldBe(CoachingErrors.SelfPickPerWeekOutOfRange);

        link.SelfPickPerWeek.ShouldBe(2);
    }

    [Fact]
    public void AllowSelfPick_LinkWithoutPeriod_FailsWithSelfPickNeedsPeriod()
    {
        var link = (TrainerLink)Activator.CreateInstance(typeof(TrainerLink), nonPublic: true)!;

        link.AllowSelfPick(3).Error.ShouldBe(CoachingErrors.SelfPickNeedsPeriod);
        link.SelfPickPerWeek.ShouldBeNull();
    }

    [Fact]
    public void AllowSelfPick_EndedLink_FailsWithLinkAlreadyEnded()
    {
        var link = Open();
        link.End(StartedOn.AddDays(3), TrainerLinkEndReason.ByTrainer).IsSuccess.ShouldBeTrue();

        link.AllowSelfPick(3).Error.ShouldBe(CoachingErrors.LinkAlreadyEnded);
    }

    [Fact]
    public void StopSelfPick_Allowed_TakesItBack()
    {
        var link = Open();
        link.AllowSelfPick(3).IsSuccess.ShouldBeTrue();

        link.StopSelfPick();

        link.SelfPickPerWeek.ShouldBeNull();
    }

    // ---- «شاگردان قبلی» (15.7s) ----

    /// <summary>The first day after <see cref="Open"/>'s 30 days: the period is over.</summary>
    private static readonly DateOnly PeriodOver = StartedOn.AddDays(CoachingPeriod.DefaultDays);

    [Fact]
    public void MoveToPast_PeriodOver_MovesThemToday()
    {
        var link = Open();

        link.MoveToPast(PeriodOver).IsSuccess.ShouldBeTrue();

        link.MovedToPastOn.ShouldBe(PeriodOver);
        link.IsPast.ShouldBeTrue();
        link.IsOpen.ShouldBeTrue();
    }

    [Fact]
    public void MoveToPast_PeriodsLastDay_FailsWithStudentNotInactive()
    {
        // The last day still counts: the coaching runs, so the student is active.
        var link = Open();

        link.MoveToPast(PeriodOver.AddDays(-1)).Error.ShouldBe(CoachingErrors.StudentNotInactive);

        link.MovedToPastOn.ShouldBeNull();
    }

    [Fact]
    public void MoveToPast_LinkWithoutPeriod_FailsWithStudentNotInactive()
    {
        // A link from before the periods is active until the trainer types its days left.
        var link = (TrainerLink)Activator.CreateInstance(typeof(TrainerLink), nonPublic: true)!;

        link.MoveToPast(PeriodOver).Error.ShouldBe(CoachingErrors.StudentNotInactive);
    }

    [Fact]
    public void MoveToPast_AlreadyThere_KeepsTheFirstDay()
    {
        var link = Open();
        link.MoveToPast(PeriodOver).IsSuccess.ShouldBeTrue();

        link.MoveToPast(PeriodOver.AddDays(4)).IsSuccess.ShouldBeTrue();

        link.MovedToPastOn.ShouldBe(PeriodOver);
    }

    [Fact]
    public void MoveToPast_EndedLink_FailsWithLinkAlreadyEnded()
    {
        var link = Open();
        link.End(PeriodOver, TrainerLinkEndReason.ByTrainer).IsSuccess.ShouldBeTrue();

        link.MoveToPast(PeriodOver).Error.ShouldBe(CoachingErrors.LinkAlreadyEnded);
    }

    [Fact]
    public void BringBack_Past_TakesThemOut()
    {
        var link = Open();
        link.MoveToPast(PeriodOver).IsSuccess.ShouldBeTrue();

        link.BringBack().IsSuccess.ShouldBeTrue();

        link.MovedToPastOn.ShouldBeNull();
        link.IsPast.ShouldBeFalse();
    }

    [Fact]
    public void BringBack_NotPast_ChangesNothing()
    {
        var link = Open();

        link.BringBack().IsSuccess.ShouldBeTrue();

        link.MovedToPastOn.ShouldBeNull();
    }

    [Fact]
    public void BringBack_EndedLink_FailsWithLinkAlreadyEnded()
    {
        var link = Open();
        link.MoveToPast(PeriodOver).IsSuccess.ShouldBeTrue();
        link.End(PeriodOver, TrainerLinkEndReason.ByMember).IsSuccess.ShouldBeTrue();

        link.BringBack().Error.ShouldBe(CoachingErrors.LinkAlreadyEnded);

        link.MovedToPastOn.ShouldBe(PeriodOver);
    }

    [Fact]
    public void Renew_Past_TakesThemOut()
    {
        // A «تمدید» brings the student straight back to «شاگردان من».
        var link = Open();
        link.MoveToPast(PeriodOver).IsSuccess.ShouldBeTrue();

        link.Renew(30, PeriodOver.AddDays(2)).IsSuccess.ShouldBeTrue();

        link.MovedToPastOn.ShouldBeNull();
    }

    [Fact]
    public void Renew_WrongDays_KeepsThemPast()
    {
        var link = Open();
        link.MoveToPast(PeriodOver).IsSuccess.ShouldBeTrue();

        link.Renew(CoachingPeriod.MaxDays + 1, PeriodOver).Error.ShouldBe(CoachingErrors.PeriodDaysOutOfRange);

        link.MovedToPastOn.ShouldBe(PeriodOver);
    }

    private static TrainerLink Open() =>
        TrainerRequest.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), StartedOn, madeToday: 0).Value.Accept(StartedOn).Value;
}
