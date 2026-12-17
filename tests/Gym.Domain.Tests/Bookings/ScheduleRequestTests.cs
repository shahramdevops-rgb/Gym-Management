using Gym.Domain.Bookings;
using Gym.Domain.Coaching;

namespace Gym.Domain.Tests.Bookings;

/// <summary>The student picks their sessions (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d).</summary>
public sealed class ScheduleRequestTests
{
    /// <summary>The gym's day the trainer accepted the student: a 30-day period from it.</summary>
    private static readonly DateOnly AcceptedOn = new(2026, 11, 10);

    /// <summary>The period's last day.</summary>
    private static readonly DateOnly LastDay = AcceptedOn.AddDays(29);

    private static readonly DateOnly Today = AcceptedOn.AddDays(5);

    private static readonly WeeklySlot Saturday13 = BookingRulesTests.Slot(DayOfWeek.Saturday, 13);
    private static readonly WeeklySlot Saturday17 = BookingRulesTests.Slot(DayOfWeek.Saturday, 17);
    private static readonly WeeklySlot Monday13 = BookingRulesTests.Slot(DayOfWeek.Monday, 13);
    private static readonly WeeklySlot Wednesday13 = BookingRulesTests.Slot(DayOfWeek.Wednesday, 13);

    // ---- Sending it ----

    [Fact]
    public void Create_AllowedStudent_WaitsWithTheSlots()
    {
        var link = Allowed(perWeek: 3);

        var request = ScheduleRequest.Create(link, [Saturday13, Monday13], Today).Value;

        request.LinkId.ShouldBe(link.Id);
        request.TrainerId.ShouldBe(link.TrainerId);
        request.MemberId.ShouldBe(link.MemberId);
        request.RequestedOn.ShouldBe(Today);
        request.Status.ShouldBe(ScheduleRequestStatus.Waiting);
        request.IsWaiting.ShouldBeTrue();
        request.AnsweredOn.ShouldBeNull();
        request.WeeklySlots().ShouldBe([Saturday13, Monday13]);
        request.Slots.ShouldAllBe(slot => slot.RequestId == request.Id);
    }

    [Fact]
    public void Create_NotAllowed_FailsWithSelfPickNotAllowed()
    {
        ScheduleRequest.Create(Link(), [Saturday13], Today).Error.ShouldBe(BookingErrors.SelfPickNotAllowed);
    }

    [Fact]
    public void Create_PermissionTakenBack_FailsWithSelfPickNotAllowed()
    {
        var link = Allowed(perWeek: 3);
        link.StopSelfPick();

        ScheduleRequest.Create(link, [Saturday13], Today).Error.ShouldBe(BookingErrors.SelfPickNotAllowed);
    }

    [Fact]
    public void Create_OnThePeriodsLastDay_Waits()
    {
        ScheduleRequest.Create(Allowed(perWeek: 3), [Saturday13], LastDay).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Create_PeriodOver_FailsWithPeriodOver()
    {
        ScheduleRequest.Create(Allowed(perWeek: 3), [Saturday13], LastDay.AddDays(1)).Error.ShouldBe(BookingErrors.PeriodOver);
    }

    [Fact]
    public void Create_EndedLink_FailsWithNotAStudent()
    {
        var link = Allowed(perWeek: 3);
        link.End(Today, TrainerLinkEndReason.ByMember).IsSuccess.ShouldBeTrue();

        ScheduleRequest.Create(link, [Saturday13], Today).Error.ShouldBe(BookingErrors.NotAStudent);
    }

    [Fact]
    public void Create_MoreThanAllowed_FailsWithSelfPickTooMany()
    {
        ScheduleRequest.Create(Allowed(perWeek: 2), [Saturday13, Monday13, Wednesday13], Today)
            .Error.ShouldBe(BookingErrors.SelfPickTooMany);
    }

    [Fact]
    public void Create_TwoOnOneDay_FailsWithSelfPickOnePerDay()
    {
        ScheduleRequest.Create(Allowed(perWeek: 3), [Saturday13, Saturday17], Today).Error.ShouldBe(BookingErrors.SelfPickOnePerDay);
    }

    [Fact]
    public void Create_NoSlots_FailsWithScheduleWithoutSessions()
    {
        ScheduleRequest.Create(Allowed(perWeek: 3), [], Today).Error.ShouldBe(BookingErrors.ScheduleWithoutSessions);
    }

    // ---- The trainer's answer ----

    [Fact]
    public void Accept_Waiting_IsAcceptedOnThatDay()
    {
        var request = Waiting();

        request.Accept(Today.AddDays(1)).IsSuccess.ShouldBeTrue();

        request.Status.ShouldBe(ScheduleRequestStatus.Accepted);
        request.IsWaiting.ShouldBeFalse();
        request.AnsweredOn.ShouldBe(Today.AddDays(1));
    }

    [Fact]
    public void Decline_Waiting_IsDeclinedOnThatDay()
    {
        var request = Waiting();

        request.Decline(Today).IsSuccess.ShouldBeTrue();

        request.Status.ShouldBe(ScheduleRequestStatus.Declined);
        request.AnsweredOn.ShouldBe(Today);
    }

    [Fact]
    public void Accept_ClockWentBack_AnswersOnTheDayItWasSent()
    {
        var request = Waiting();

        request.Accept(Today.AddDays(-1)).IsSuccess.ShouldBeTrue();

        request.AnsweredOn.ShouldBe(Today);
    }

    // ---- Closed without an answer ----

    [Fact]
    public void Cancel_Waiting_IsCancelledWithNoAnswerDay()
    {
        var request = Waiting();

        request.Cancel().IsSuccess.ShouldBeTrue();

        request.Status.ShouldBe(ScheduleRequestStatus.Cancelled);
        request.AnsweredOn.ShouldBeNull();
    }

    [Theory]
    [InlineData(ScheduleRequestStatus.Replaced)]
    [InlineData(ScheduleRequestStatus.Superseded)]
    [InlineData(ScheduleRequestStatus.PermissionStopped)]
    [InlineData(ScheduleRequestStatus.LinkEnded)]
    public void CloseAs_AWayItCloses_ClosesWithNoAnswerDay(ScheduleRequestStatus outcome)
    {
        var request = Waiting();

        request.CloseAs(outcome).IsSuccess.ShouldBeTrue();

        request.Status.ShouldBe(outcome);
        request.AnsweredOn.ShouldBeNull();
    }

    [Theory]
    [InlineData(ScheduleRequestStatus.Waiting)]
    [InlineData(ScheduleRequestStatus.Accepted)]
    [InlineData(ScheduleRequestStatus.Declined)]
    [InlineData(ScheduleRequestStatus.Cancelled)]
    public void CloseAs_AnAnswerOrWaiting_Throws(ScheduleRequestStatus outcome)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Waiting().CloseAs(outcome));
    }

    [Fact]
    public void AnswerOrClose_NoLongerWaiting_FailsWithNotWaitingAndKeepsTheFirst()
    {
        var request = Waiting();
        request.Cancel().IsSuccess.ShouldBeTrue();

        request.Accept(Today).Error.ShouldBe(BookingErrors.ScheduleRequestNotWaiting);
        request.Decline(Today).Error.ShouldBe(BookingErrors.ScheduleRequestNotWaiting);
        request.Cancel().Error.ShouldBe(BookingErrors.ScheduleRequestNotWaiting);
        request.CloseAs(ScheduleRequestStatus.Replaced).Error.ShouldBe(BookingErrors.ScheduleRequestNotWaiting);

        request.Status.ShouldBe(ScheduleRequestStatus.Cancelled);
        request.AnsweredOn.ShouldBeNull();
    }

    // ---- Helpers ----

    private static TrainerLink Link() =>
        TrainerRequest.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), AcceptedOn, madeToday: 0).Value.Accept(AcceptedOn).Value;

    private static TrainerLink Allowed(int perWeek)
    {
        var link = Link();
        link.AllowSelfPick(perWeek).IsSuccess.ShouldBeTrue();

        return link;
    }

    private static ScheduleRequest Waiting() => ScheduleRequest.Create(Allowed(perWeek: 3), [Saturday13], Today).Value;
}
