using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Trainers;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Bookings;

/// <summary>
/// The student picks their sessions (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>,
/// task 15.6d): the trainer lets a student pick up to n of the weekly sessions, the student sends a
/// pick, and the trainer confirms it (saved as their own save would) or declines it. A pick holds its
/// places while it waits (15.6g), and closes when the trainer saves a program, takes the permission
/// back, or the coaching ends.
/// </summary>
/// <remarks>The clock is the real one: the pattern starts tomorrow, so no session has started.</remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class ScheduleRequestTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string TrainerPhone = "+989351234567";
    private const string MemberPhone = "+989121234567";
    private const string OtherMemberPhone = "+989121112233";
    private const string MySessionsPath = "/api/site/me/sessions";
    private const string SendPath = "/api/site/me/sessions/schedule-request";
    private const string StudentsPath = "/api/site/coaching/students";
    private const string PicksPath = "/api/site/coaching/schedule-requests";

    // ---- The trainer's permission ----

    [Fact]
    public async Task Allow_Student_SeesTheChoicesWithoutVipToThePeriodsLastDay()
    {
        var gym = await GymAsync();

        using var allowed = await AllowAsync(gym, 2);

        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await allowed.ReadJsonAsync()).GetProperty("selfPickPerWeek").GetInt32().ShouldBe(2);
        var pick = (await MineAsync(gym)).GetProperty("selfPick");
        pick.GetProperty("perWeek").GetInt32().ShouldBe(2);
        pick.GetProperty("periodOver").GetBoolean().ShouldBeFalse();
        pick.GetProperty("endsOn").GetString().ShouldBe(Iso(Today().AddDays(CoachingPeriod.DefaultDays - 1)));
        Choices(pick).ShouldBe(["Monday 13:00:00 free", "Saturday 13:00:00 free", "Saturday 17:00:00 free"]);
        pick.GetProperty("waiting").ValueKind.ShouldBe(JsonValueKind.Null);
        pick.GetProperty("declined").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task MySessions_NotAllowed_HasNoPick()
    {
        var gym = await GymAsync();

        (await MineAsync(gym)).GetProperty("selfPick").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task Allow_OutOfRange_Returns400(int perWeek)
    {
        var gym = await GymAsync();

        using var allowed = await AllowAsync(gym, perWeek);

        allowed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await allowed.ReadErrorCodeAsync()).ShouldBe(CoachingErrors.SelfPickPerWeekOutOfRange.Code);
    }

    [Fact]
    public async Task Allow_AsTheMember_Returns403()
    {
        var gym = await GymAsync();

        using var allowed = await SendJsonAsync(gym, HttpMethod.Put, SelfPickPath(gym), new { perWeek = 2 }, gym.MemberToken);

        allowed.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- The student sends a pick ----

    [Fact]
    public async Task Send_Allowed_WaitsAndTheTrainerSeesIt()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        var waiting = (await sent.ReadJsonAsync()).GetProperty("selfPick").GetProperty("waiting");
        waiting.GetProperty("requestedOn").GetString().ShouldBe(Iso(Today()));
        waiting.GetProperty("slots").GetArrayLength().ShouldBe(2);
        var request = (await RequestsAsync()).ShouldHaveSingleItem();
        request.Status.ShouldBe(ScheduleRequestStatus.Waiting);
        request.MemberId.ShouldBe(gym.MemberId);
        request.TrainerId.ShouldBe(gym.TrainerId);
        (await SchedulesAsync()).ShouldBeEmpty();

        var item = (await GetJsonAsync(gym.Client, StudentsPath, gym.TrainerToken)).GetProperty("scheduleRequests")
            .EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("memberId").GetGuid().ShouldBe(gym.MemberId);
        item.GetProperty("request").GetProperty("id").GetGuid().ShouldBe(request.Id);
        (await StudentAsync(gym)).GetProperty("scheduleRequest").GetProperty("id").GetGuid().ShouldBe(request.Id);
    }

    [Fact]
    public async Task Send_SmsOn_AsksForTheTrainersSms()
    {
        await TurnSmsOnAsync();
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        var scheduler = Scheduler();

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        scheduler.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe((await RequestsAsync()).Single().Id);
    }

    [Fact]
    public async Task Send_SmsOffAsItStarts_AsksForNothing()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        var scheduler = Scheduler();

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        scheduler.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Send_NotAllowed_Returns403SelfPickNotAllowed()
    {
        var gym = await GymAsync();

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SelfPickNotAllowed.Code);
        (await RequestsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Send_AVipSession_Returns422SelfPickNotOffered()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Wednesday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SelfPickNotOffered.Code);
        (await RequestsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Send_TwoOnOneDay_Returns400SelfPickOnePerDay()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 3);

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Saturday, 17));

        sent.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SelfPickOnePerDay.Code);
    }

    [Fact]
    public async Task Send_MoreThanAllowed_Returns400SelfPickTooMany()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 1);

        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SelfPickTooMany.Code);
    }

    [Fact]
    public async Task Send_ASessionFullOfOthers_IsShownFullAndRefused()
    {
        var gym = await GymAsync();
        await AddStudentOnMondayAsync(gym);
        using var allowed = await AllowAsync(gym, 2);

        Choices((await MineAsync(gym)).GetProperty("selfPick")).ShouldContain("Monday 13:00:00 full");
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
        (await RequestsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Send_Again_ReplacesTheOneWaiting()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var first = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        using var again = await PickAsync(gym, Slot(DayOfWeek.Saturday, 17));

        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestsAsync()).Select(request => request.Status)
            .ShouldBe([ScheduleRequestStatus.Replaced, ScheduleRequestStatus.Waiting]);
    }

    [Fact]
    public async Task Send_PeriodOver_Returns422PeriodOver()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        await MovePeriodBackAsync(40);

        (await MineAsync(gym)).GetProperty("selfPick").GetProperty("periodOver").GetBoolean().ShouldBeTrue();
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        sent.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.PeriodOver.Code);
    }

    [Fact]
    public async Task Cancel_Waiting_IsCancelled()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        using var cancelled = await PostAsync(gym, $"{SendPath}/cancel", gym.MemberToken);

        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await cancelled.ReadJsonAsync()).GetProperty("selfPick").GetProperty("waiting").ValueKind.ShouldBe(JsonValueKind.Null);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Cancelled);
    }

    [Fact]
    public async Task Cancel_NothingWaiting_Returns409NoScheduleRequest()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);

        using var cancelled = await PostAsync(gym, $"{SendPath}/cancel", gym.MemberToken);

        cancelled.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await cancelled.ReadErrorCodeAsync()).ShouldBe(BookingErrors.NoScheduleRequest.Code);
    }

    // ---- The trainer's answer ----

    [Fact]
    public async Task Accept_Waiting_SavesTheProgramFromTodayToThePeriodsLastDay()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13));
        var requestId = (await RequestsAsync()).Single().Id;

        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        var check = await accepted.ReadJsonAsync();
        check.GetProperty("full").EnumerateArray().ShouldBeEmpty();
        check.GetProperty("sessions").GetInt32().ShouldBeGreaterThan(0);
        var request = (await RequestsAsync()).ShouldHaveSingleItem();
        request.Status.ShouldBe(ScheduleRequestStatus.Accepted);
        request.AnsweredOn.ShouldBe(Today());
        var schedule = (await SchedulesAsync()).ShouldHaveSingleItem();
        schedule.StartsOn.ShouldBe(Today());
        schedule.EndsOn.ShouldBe(Today().AddDays(CoachingPeriod.DefaultDays - 1));
        schedule.Slots.Select(slot => slot.Day).Order().ShouldBe([DayOfWeek.Monday, DayOfWeek.Saturday]);
        var mine = await MineAsync(gym);
        mine.GetProperty("selfPick").GetProperty("waiting").ValueKind.ShouldBe(JsonValueKind.Null);
        mine.GetProperty("selfPick").GetProperty("declined").GetBoolean().ShouldBeFalse();
        mine.GetProperty("sessions").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Accept_CapacityLoweredSinceItWasSent_SavesNothingAndNamesTheDates()
    {
        // The pick held its place (15.6g), but the trainer took the place away.
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var theirs = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Saturday, 13));
        theirs.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        await SetSaturdayCapacityAsync(gym, 1);

        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        var full = (await accepted.ReadJsonAsync()).GetProperty("full").EnumerateArray().ToList();
        full.ShouldNotBeEmpty();
        full.ShouldAllBe(date => date.GetProperty("start").GetString() == "13:00:00" && date.GetProperty("waiting").GetInt32() == 0);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Waiting);
        (await SchedulesAsync()).ShouldAllBe(schedule => schedule.MemberId != gym.MemberId);
    }

    [Fact]
    public async Task Accept_Twice_Returns409NotWaiting()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        using var first = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        using var again = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await again.ReadErrorCodeAsync()).ShouldBe(BookingErrors.ScheduleRequestNotWaiting.Code);
        (await SchedulesAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Accept_PeriodOverSinceItWasSent_Returns422PeriodOver()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        await MovePeriodBackAsync(40);

        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await accepted.ReadErrorCodeAsync()).ShouldBe(BookingErrors.PeriodOver.Code);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Waiting);
    }

    [Fact]
    public async Task Accept_InThePeriodsLastDaysADayNoLongerComes_SavesTheOthers()
    {
        // Confirmed late, in the period's last week: a picked day with no date left before the end is
        // left out, not refused as a session the trainer does not have (1405/09/26).
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        var lastDay = Today();
        while (lastDay.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Monday))
        {
            lastDay = lastDay.AddDays(1);
        }

        await EndPeriodOnAsync(lastDay);
        await StartPatternTodayAsync();

        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await accepted.ReadJsonAsync()).GetProperty("full").EnumerateArray().ShouldBeEmpty();
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Accepted);
        var schedule = (await SchedulesAsync()).ShouldHaveSingleItem();
        schedule.EndsOn.ShouldBe(lastDay);
        schedule.Slots.ShouldHaveSingleItem().Day.ShouldBe(lastDay.DayOfWeek);
    }

    [Fact]
    public async Task Accept_NoPickedDayComesBeforeTheEnd_Returns422PeriodOverAndStillWaits()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        var notToday = Today().DayOfWeek == DayOfWeek.Saturday ? DayOfWeek.Monday : DayOfWeek.Saturday;
        using var sent = await PickAsync(gym, Slot(notToday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        await EndPeriodOnAsync(Today());

        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await accepted.ReadErrorCodeAsync()).ShouldBe(BookingErrors.PeriodOver.Code);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Waiting);
    }

    [Fact]
    public async Task Send_NoSlotsList_Returns400()
    {
        // A missing list is a bad request, not an unexpected failure.
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);

        using var sent = await SendJsonAsync(gym, HttpMethod.Post, SendPath, new { slots = (object?)null }, gym.MemberToken);

        sent.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Accept_AnotherTrainersPick_Returns404AndItStillWaits()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        var otherTrainerToken = await OtherTrainerTokenAsync(gym);

        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", otherTrainerToken);
        using var declined = await PostAsync(gym, $"{PicksPath}/{requestId}/decline", otherTrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        declined.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Waiting);
    }

    [Fact]
    public async Task Allow_AnotherTrainersStudent_Returns422NotAStudent()
    {
        var gym = await GymAsync();
        var otherTrainerToken = await OtherTrainerTokenAsync(gym);

        using var allowed = await SendJsonAsync(gym, HttpMethod.Put, SelfPickPath(gym), new { perWeek = 2 }, otherTrainerToken);

        allowed.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await allowed.ReadErrorCodeAsync()).ShouldBe(BookingErrors.NotAStudent.Code);
    }

    [Fact]
    public async Task EndMyTrainer_PickWaiting_ClosesItAsTheLinkEnded()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        using var ended = await PostAsync(gym, "/api/site/coaching/my-trainer/end", gym.MemberToken);

        ended.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.LinkEnded);
    }

    [Fact]
    public async Task StopTrainer_PickWaiting_ClosesItAsTheLinkEnded()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var ownerToken = await gym.Client.LoginForAccessTokenAsync("owner", TestUsers.Password);

        using var stopped = await gym.Client.SendAsync(
            Send(HttpMethod.Post, $"/api/trainers/{gym.TrainerId}/stop", ownerToken), TestContext.Current.CancellationToken);

        stopped.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.LinkEnded);
    }

    [Fact]
    public async Task Accept_StudentTheDeskDeactivated_IsLeftOutAndReturns404()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        await DeactivateAsync(gym.MemberId);

        (await GetJsonAsync(gym.Client, StudentsPath, gym.TrainerToken)).GetProperty("scheduleRequests").EnumerateArray().ShouldBeEmpty();
        using var accepted = await PostAsync(gym, $"{PicksPath}/{requestId}/accept", gym.TrainerToken);

        accepted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await accepted.ReadErrorCodeAsync()).ShouldBe(BookingErrors.ScheduleRequestNotFound.Code);
    }

    [Fact]
    public async Task Decline_Waiting_TheStudentSeesItDeclinedUntilTheyPickAgain()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        var requestId = (await RequestsAsync()).Single().Id;

        using var declined = await PostAsync(gym, $"{PicksPath}/{requestId}/decline", gym.TrainerToken);

        declined.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await declined.ReadJsonAsync()).GetProperty("scheduleRequests").EnumerateArray().ShouldBeEmpty();
        var request = (await RequestsAsync()).ShouldHaveSingleItem();
        request.Status.ShouldBe(ScheduleRequestStatus.Declined);
        request.AnsweredOn.ShouldBe(Today());
        (await MineAsync(gym)).GetProperty("selfPick").GetProperty("declined").GetBoolean().ShouldBeTrue();

        using var again = await PickAsync(gym, Slot(DayOfWeek.Saturday, 17));
        var pick = (await again.ReadJsonAsync()).GetProperty("selfPick");
        pick.GetProperty("declined").GetBoolean().ShouldBeFalse();
        pick.GetProperty("waiting").ValueKind.ShouldBe(JsonValueKind.Object);
    }

    // ---- Closed without an answer ----

    [Fact]
    public async Task TrainersOwnSave_ClosesThePickAsSuperseded()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        using var saved = await SendJsonAsync(gym, HttpMethod.Put, $"{StudentsPath}/{gym.MemberId}/schedule", new
        {
            startsOn = Iso(Today()),
            endsOn = Iso(Today().AddDays(13)),
            slots = new[] { Slot(DayOfWeek.Saturday, 17) },
        });

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Superseded);
    }

    [Fact]
    public async Task Stop_PermissionTakenBack_ClosesThePickAndHidesTheGrid()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        using var stopped = await SendJsonAsync(gym, HttpMethod.Put, SelfPickPath(gym), new { perWeek = (int?)null });

        stopped.StatusCode.ShouldBe(HttpStatusCode.OK);
        var student = await stopped.ReadJsonAsync();
        student.GetProperty("selfPickPerWeek").ValueKind.ShouldBe(JsonValueKind.Null);
        student.GetProperty("scheduleRequest").ValueKind.ShouldBe(JsonValueKind.Null);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.PermissionStopped);
        (await MineAsync(gym)).GetProperty("selfPick").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task EndCoaching_ClosesThePickAsLinkEnded()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));

        using var ended = await PostAsync(gym, $"{StudentsPath}/{gym.MemberId}/end", gym.TrainerToken);

        ended.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.LinkEnded);
    }

    // ---- Its places are held while it waits (15.6g) ----

    [Fact]
    public async Task Waiting_AnotherStudentsGrid_ShowsTheSessionFullAndRefusesIt()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var allowed = await AllowAsync(gym, 2);
        using var otherAllowed = await AllowAsync(gym with { MemberId = other.Id }, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);

        Choices((await MineAsync(gym with { MemberToken = other.Token })).GetProperty("selfPick")).ShouldContain("Monday 13:00:00 full");
        using var theirs = await PickAsync(gym with { MemberToken = other.Token }, Slot(DayOfWeek.Monday, 13));

        theirs.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await theirs.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
        // The student's own grid still offers it: the place held is theirs.
        Choices((await MineAsync(gym)).GetProperty("selfPick")).ShouldContain("Monday 13:00:00 free");
    }

    [Fact]
    public async Task Waiting_TheTrainersSaveForAnother_IsRefusedAndTheCheckSaysOneWaits()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));

        using var check = await SendJsonAsync(gym, HttpMethod.Post, $"{StudentsPath}/{other.Id}/schedule/check", ScheduleBody(Slot(DayOfWeek.Monday, 13)));
        using var save = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Monday, 13));

        var full = (await check.ReadJsonAsync()).GetProperty("full").EnumerateArray().ToList();
        full.ShouldNotBeEmpty();
        full.ShouldAllBe(date => date.GetProperty("waiting").GetInt32() == 1);
        save.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await save.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
        (await SchedulesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Waiting_AnotherStudentsMove_IsNotOfferedAndRefused()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var program = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Saturday, 13));
        program.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        var (saturday, monday) = (Next(DayOfWeek.Saturday), Next(DayOfWeek.Monday));

        var openings = (await GetJsonAsync(gym.Client, MySessionsPath, other.Token)).GetProperty("openings").EnumerateArray().ToList();
        openings.ShouldNotContain(opening => opening.GetProperty("date").GetString() == Iso(monday));
        using var moved = await MoveAsync(gym, other.Token, saturday, monday);

        moved.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await moved.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
    }

    [Fact]
    public async Task Waiting_AnotherStudentsOpenings_CountItsPlaceAsTaken()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var program = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Saturday, 13));
        program.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 17));
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);

        var opening = (await GetJsonAsync(gym.Client, MySessionsPath, other.Token)).GetProperty("openings").EnumerateArray()
            .Single(row => row.GetProperty("date").GetString() == Iso(Next(DayOfWeek.Saturday)) && row.GetProperty("start").GetString() == "17:00:00");

        opening.GetProperty("free").GetInt32().ShouldBe(4);
    }

    [Fact]
    public async Task Waiting_OneAlreadyIn_KeepsTheirPlaceBeforeThePick()
    {
        // Both had room when the pick was sent; the trainer lowered the capacity to one after.
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var program = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Saturday, 13));
        program.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var allowed = await AllowAsync(gym, 2);
        using var otherAllowed = await AllowAsync(gym with { MemberId = other.Id }, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        await SetSaturdayCapacityAsync(gym, 1);

        Choices((await MineAsync(gym with { MemberToken = other.Token })).GetProperty("selfPick")).ShouldContain("Saturday 13:00:00 free");
        using var saved = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13));

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SchedulesAsync()).ShouldHaveSingleItem().Slots.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Waiting_AnotherTrainersSessionAtTheSameTime_IsNotHeld()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        var theirToken = await OtherTrainerTokenAsync(gym);
        var theirs = gym with { TrainerToken = theirToken, TrainerId = await OtherTrainerIdAsync(gym) };
        using var pattern = await SendJsonAsync(theirs, HttpMethod.Put, "/api/site/timetable/pattern", new
        {
            startsOn = Iso(Today().AddDays(1)),
            sessions = new[] { Weekly(DayOfWeek.Monday, 13, 1) },
        });
        pattern.StatusCode.ShouldBe(HttpStatusCode.OK);
        var student = await AddStudentAsync(theirs);

        (await WaitingOnAsync(theirs, Next(DayOfWeek.Monday))).ShouldBe(0);
        using var saved = await SetScheduleAsync(theirs, student.Id, Slot(DayOfWeek.Monday, 13));

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Waiting_PeriodRenewed_HoldsItsPlacesToTheNewLastDay()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        var monday = Next(DayOfWeek.Monday);
        while (monday < Today().AddDays(CoachingPeriod.DefaultDays))
        {
            monday = monday.AddDays(7);
        }

        (await WaitingOnAsync(gym, monday)).ShouldBe(0);
        using var renewed = await SendJsonAsync(gym, HttpMethod.Post, $"{StudentsPath}/{gym.MemberId}/period", new { days = CoachingPeriod.DefaultDays });
        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await WaitingOnAsync(gym, monday)).ShouldBe(1);
    }

    [Fact]
    public async Task Waiting_AnotherStudentsReturnToADateTheyLeft_IsRefused()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var program = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Monday, 13));
        var mondays = await LeaveEveryMondayAsync(gym, other.Id);
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var back = await SendJsonAsync(gym, HttpMethod.Post, $"{MySessionsPath}/return", new
        {
            date = Iso(mondays[0]),
            start = "13:00:00",
            end = "14:00:00",
        }, other.Token);

        back.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await back.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
    }

    [Theory]
    [InlineData("decline")]
    [InlineData("cancel")]
    [InlineData("replace")]
    [InlineData("stop")]
    [InlineData("end")]
    [InlineData("save")]
    [InlineData("deactivate")]
    public async Task Closed_HoweverItCloses_FreesItsPlaces(string how)
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        var requestId = (await RequestsAsync()).Single().Id;
        using var refused = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Monday, 13));
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // Deactivated at the desk, the pick waits on, but the trainer cannot see it to free its places.
        if (how == "deactivate")
        {
            await DeactivateAsync(gym.MemberId);
        }
        else
        {
            using var closed = await (how switch
            {
                "decline" => PostAsync(gym, $"{PicksPath}/{requestId}/decline", gym.TrainerToken),
                "cancel" => PostAsync(gym, $"{SendPath}/cancel", gym.MemberToken),
                "replace" => PickAsync(gym, Slot(DayOfWeek.Saturday, 13)),
                "stop" => SendJsonAsync(gym, HttpMethod.Put, SelfPickPath(gym), new { perWeek = (int?)null }),
                "save" => SetScheduleAsync(gym, gym.MemberId, Slot(DayOfWeek.Saturday, 13)),
                _ => PostAsync(gym, $"{StudentsPath}/{gym.MemberId}/end", gym.TrainerToken),
            });
            closed.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var saved = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Monday, 13));

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Send_TwoAtOnceForTheLastPlace_OneIsRefused()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var allowed = await AllowAsync(gym, 2);
        using var otherAllowed = await AllowAsync(gym with { MemberId = other.Id }, 2);

        var answers = await Task.WhenAll(
            PickAsync(gym, Slot(DayOfWeek.Monday, 13)),
            PickAsync(gym with { MemberToken = other.Token }, Slot(DayOfWeek.Monday, 13)));

        answers.Select(answer => answer.StatusCode).ShouldBe([HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity], ignoreOrder: true);
        (await RequestsAsync()).ShouldHaveSingleItem().Status.ShouldBe(ScheduleRequestStatus.Waiting);
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Send_AMoveTakesTheLastPlaceFirst_WaitsForItAndIsRefused()
    {
        // Two sends already queue on the coaching lock; a move takes only the trainer's.
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var allowed = await AllowAsync(gym, 2);

        using var sent = await SendWhileTheTrainerIsLockedAsync(gym, () => PickAsync(gym, Slot(DayOfWeek.Monday, 13)), (db, link) =>
            db.SessionBookings.Add(SessionBooking.Create(
                gym.TrainerId, other.Id, link.Id, Next(DayOfWeek.Monday), new TimeOnly(13, 0), new TimeOnly(14, 0), BookedBy.Member, Today(), new TimeOnly(7, 0)).Value), other.Id);

        sent.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await sent.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
        (await RequestsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Move_APickTakesTheLastPlaceFirst_WaitsForItAndIsRefused()
    {
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var program = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Saturday, 13));
        program.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var allowed = await AllowAsync(gym, 2);

        using var moved = await SendWhileTheTrainerIsLockedAsync(
            gym,
            () => MoveAsync(gym, other.Token, Next(DayOfWeek.Saturday), Next(DayOfWeek.Monday)),
            (db, link) => db.ScheduleRequests.Add(
                ScheduleRequest.Create(link, [new WeeklySlot(DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(14, 0))], Today()).Value),
            gym.MemberId);

        moved.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await moved.ReadErrorCodeAsync()).ShouldBe(BookingErrors.SessionFull.Code);
    }

    [Fact]
    public async Task Accept_MorePicksThanRoom_TheFirstSentHasThePlace()
    {
        // Both were sent with room; the trainer lowered the capacity after. If each held its place
        // against the other, neither could be confirmed.
        var gym = await GymAsync();
        var other = await AddStudentAsync(gym);
        using var allowed = await AllowAsync(gym, 2);
        using var otherAllowed = await AllowAsync(gym with { MemberId = other.Id }, 2);
        using var first = await PickAsync(gym, Slot(DayOfWeek.Saturday, 13));
        using var second = await PickAsync(gym with { MemberToken = other.Token }, Slot(DayOfWeek.Saturday, 13));
        var requests = await RequestsAsync();
        await SetSaturdayCapacityAsync(gym, 1);

        using var later = await PostAsync(gym, $"{PicksPath}/{requests[1].Id}/accept", gym.TrainerToken);
        using var earlier = await PostAsync(gym, $"{PicksPath}/{requests[0].Id}/accept", gym.TrainerToken);

        var full = (await later.ReadJsonAsync()).GetProperty("full").EnumerateArray().ToList();
        full.ShouldNotBeEmpty();
        full.ShouldAllBe(date => date.GetProperty("waiting").GetInt32() == 1);
        (await earlier.ReadJsonAsync()).GetProperty("full").EnumerateArray().ShouldBeEmpty();
        (await SchedulesAsync()).ShouldHaveSingleItem().MemberId.ShouldBe(gym.MemberId);
    }

    [Fact]
    public async Task Waiting_TheTrainer_SeesItBesideTheStudentsAndInTheWarning()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);
        using var sent = await PickAsync(gym, Slot(DayOfWeek.Monday, 13));
        var monday = Next(DayOfWeek.Monday);

        var session = (await GetJsonAsync(gym.Client, "/api/site/timetable", gym.TrainerToken)).GetProperty("days").EnumerateArray()
            .Single(day => day.GetProperty("date").GetString() == Iso(monday)).GetProperty("sessions").EnumerateArray().ShouldHaveSingleItem();
        (session.GetProperty("students").GetInt32(), session.GetProperty("waiting").GetInt32()).ShouldBe((0, 1));

        var roster = (await GetJsonAsync(gym.Client, $"/api/site/timetable/days/{Iso(monday)}/students", gym.TrainerToken))
            .GetProperty("sessions").EnumerateArray().ShouldHaveSingleItem();
        roster.GetProperty("students").EnumerateArray().ShouldBeEmpty();
        roster.GetProperty("waiting").EnumerateArray().ShouldHaveSingleItem().GetProperty("fullName").GetString().ShouldBe("علی کریمی");

        var closedDay = new { sessions = Array.Empty<object>() };
        using var check = await SendJsonAsync(gym, HttpMethod.Post, $"/api/site/timetable/days/{Iso(monday)}/check", closedDay);
        var impact = await check.ReadJsonAsync();
        (impact.GetProperty("students").GetInt32(), impact.GetProperty("waiting").GetInt32()).ShouldBe((0, 1));
        impact.GetProperty("sessions").EnumerateArray().ShouldHaveSingleItem().GetProperty("waiting").GetInt32().ShouldBe(1);

        // Not in the session yet, so closing the day cancels nothing for them: no notice, no SMS.
        using var closed = await SendJsonAsync(gym, HttpMethod.Put, $"/api/site/timetable/days/{Iso(monday)}", closedDay);
        closed.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().SessionCancellations.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    // ---- In the database ----

    [Fact]
    public async Task Database_SecondWaitingPickForTheSameLink_IsRefused()
    {
        var gym = await GymAsync();
        using var allowed = await AllowAsync(gym, 2);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var link = await db.TrainerLinks.Include(row => row.Periods).SingleAsync(row => row.MemberId == gym.MemberId, TestContext.Current.CancellationToken);
        db.ScheduleRequests.Add(ScheduleRequest.Create(link, [new WeeklySlot(DayOfWeek.Saturday, new TimeOnly(13, 0), new TimeOnly(14, 0))], Today()).Value);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ScheduleRequests.Add(ScheduleRequest.Create(link, [new WeeklySlot(DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(14, 0))], Today()).Value);

        var refused = await Should.ThrowAsync<UniqueConstraintException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        refused.ConstraintName.ShouldBe(CoachingConstraints.OneWaitingSchedulePick);
    }

    // ---- Helpers ----

    /// <summary>
    /// A student of the trainer, whose pattern from tomorrow has Saturday 13:00 and 17:00 (room for
    /// 5), Monday 13:00 (room for 1) and a VIP Wednesday 13:00; no program yet.
    /// </summary>
    private async Task<Gym> GymAsync()
    {
        var member = await AddMemberAsync("علی کریمی", MemberPhone);
        var trainer = await AddTrainerAsync();
        var client = Fixture.CreateClient();
        var memberToken = await SignInAsync(client, MemberPhone);
        var trainerToken = await SignInAsync(client, TrainerPhone);
        var gym = new Gym(client, trainerToken, memberToken, trainer.Id, member.Id);

        await LinkAsync(gym, memberToken);

        using var pattern = await SendJsonAsync(gym, HttpMethod.Put, "/api/site/timetable/pattern", new
        {
            startsOn = Iso(Today().AddDays(1)),
            sessions = new[]
            {
                Weekly(DayOfWeek.Saturday, 13, 5),
                Weekly(DayOfWeek.Saturday, 17, 5),
                Weekly(DayOfWeek.Monday, 13, 1),
                Weekly(DayOfWeek.Wednesday, 13, 5, isVip: true),
            },
        });
        pattern.StatusCode.ShouldBe(HttpStatusCode.OK);

        return gym;
    }

    /// <summary>Another student, put by the trainer on Mondays at 13:00, which fills them.</summary>
    private async Task AddStudentOnMondayAsync(Gym gym)
    {
        var other = await AddStudentAsync(gym);

        using var schedule = await SetScheduleAsync(gym, other.Id, Slot(DayOfWeek.Monday, 13));
        schedule.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>Another student of the trainer, signed in, with no program.</summary>
    private async Task<(Guid Id, string Token)> AddStudentAsync(Gym gym)
    {
        var other = await AddMemberAsync("سارا احمدی", OtherMemberPhone);
        var token = await SignInAsync(gym.Client, OtherMemberPhone);
        await LinkAsync(gym, token);

        return (other.Id, token);
    }

    /// <summary>The trainer's own «ذخیره برنامه», from today to the period's last day.</summary>
    private Task<HttpResponseMessage> SetScheduleAsync(Gym gym, Guid memberId, params object[] slots) =>
        SendJsonAsync(gym, HttpMethod.Put, $"{StudentsPath}/{memberId}/schedule", ScheduleBody(slots));

    private object ScheduleBody(params object[] slots) =>
        new { startsOn = Iso(Today()), endsOn = Iso(Today().AddDays(CoachingPeriod.DefaultDays - 1)), slots };

    /// <summary>The trainer takes the student out of every Monday of their program, as the student's accepted leaves do.</summary>
    private async Task<List<DateOnly>> LeaveEveryMondayAsync(Gym gym, Guid memberId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var schedule = await db.FixedSchedules.Include(row => row.Slots).SingleAsync(row => row.MemberId == memberId, TestContext.Current.CancellationToken);
        var mondays = new List<DateOnly>();
        for (var date = Next(DayOfWeek.Monday); date <= schedule.EndsOn; date = date.AddDays(7))
        {
            mondays.Add(date);
            var place = new BookedPlace(gym.TrainerId, memberId, date, new TimeOnly(13, 0), new TimeOnly(14, 0), schedule.Id, BookingId: null, By: null);
            db.SessionSkips.Add(SessionSkip.Create(place, SkipReason.Left, Today(), new TimeOnly(7, 0)).Value);
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return mondays;
    }

    /// <summary>The trainer's pattern again, from tomorrow, with another capacity on Saturdays at 13:00.</summary>
    private async Task SetSaturdayCapacityAsync(Gym gym, int capacity)
    {
        using var pattern = await SendJsonAsync(gym, HttpMethod.Put, "/api/site/timetable/pattern", new
        {
            startsOn = Iso(Today().AddDays(1)),
            sessions = new[] { Weekly(DayOfWeek.Saturday, 13, capacity), Weekly(DayOfWeek.Monday, 13, 1) },
        });
        pattern.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>The student moves their 13:00 session of <paramref name="from"/> to 13:00 on <paramref name="to"/>.</summary>
    private static Task<HttpResponseMessage> MoveAsync(Gym gym, string memberToken, DateOnly from, DateOnly to) =>
        SendJsonAsync(gym, HttpMethod.Post, $"{MySessionsPath}/move", new
        {
            date = Iso(from),
            start = "13:00:00",
            end = "14:00:00",
            toDate = Iso(to),
            toStart = "13:00:00",
            toEnd = "14:00:00",
        }, memberToken);

    /// <summary>
    /// Holds the trainer's lock as another request would, sends <paramref name="request"/>, and once it
    /// is seen waiting for that lock makes <paramref name="change"/> for <paramref name="memberId"/>'s
    /// link and lets go. Nothing is left to luck: a request that did not take the lock before it
    /// counted the room would never be seen waiting.
    /// </summary>
    private async Task<HttpResponseMessage> SendWhileTheTrainerIsLockedAsync(
        Gym gym, Func<Task<HttpResponseMessage>> request, Action<AppDbContext, TrainerLink> change, Guid memberId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await db.LockTrainerAsync(gym.TrainerId, TestContext.Current.CancellationToken);

        var answer = request();
        await WaitUntilARequestWaitsForTheTrainerAsync();

        change(db, await db.TrainerLinks.Include(link => link.Periods).SingleAsync(link => link.MemberId == memberId, TestContext.Current.CancellationToken));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);

        return await answer;
    }

    /// <summary>On a connection of its own: inside a transaction Postgres keeps showing the activity it first saw.</summary>
    private async Task WaitUntilARequestWaitsForTheTrainerAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        for (var tries = 0; tries < 200; tries++)
        {
            var waiting = await db.Database
                .SqlQuery<int>(
                    $"""
                    SELECT count(*)::int AS "Value" FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%FROM trainers%FOR UPDATE%'
                    """)
                .SingleAsync(TestContext.Current.CancellationToken);
            if (waiting > 0)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The request never came to wait for the trainer's lock.");
    }

    /// <summary>How many picks hold a place in the trainer's only session of <paramref name="date"/>.</summary>
    private static async Task<int> WaitingOnAsync(Gym gym, DateOnly date) =>
        (await GetJsonAsync(gym.Client, $"/api/site/timetable/days/{Iso(date)}/students", gym.TrainerToken))
            .GetProperty("sessions").EnumerateArray().ShouldHaveSingleItem().GetProperty("waiting").GetArrayLength();

    /// <summary>The first such day from tomorrow, when the pattern starts.</summary>
    private DateOnly Next(DayOfWeek day)
    {
        var date = Today().AddDays(1);
        while (date.DayOfWeek != day)
        {
            date = date.AddDays(1);
        }

        return date;
    }

    /// <summary>The member with <paramref name="memberToken"/> asks for the trainer, who accepts: a 30-day period from today.</summary>
    private static async Task LinkAsync(Gym gym, string memberToken)
    {
        using var ask = await SendJsonAsync(gym, HttpMethod.Post, "/api/site/coaching/my-trainer/request", new { trainerId = gym.TrainerId }, memberToken);
        ask.StatusCode.ShouldBe(HttpStatusCode.OK);
        var requestId = (await ask.ReadJsonAsync()).GetProperty("request").GetProperty("requestId").GetGuid();
        using var accepted = await PostAsync(gym, $"/api/site/coaching/requests/{requestId}/accept", gym.TrainerToken);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> AllowAsync(Gym gym, int perWeek) =>
        SendJsonAsync(gym, HttpMethod.Put, SelfPickPath(gym), new { perWeek });

    private static Task<HttpResponseMessage> PickAsync(Gym gym, params object[] slots) =>
        SendJsonAsync(gym, HttpMethod.Post, SendPath, new { slots }, gym.MemberToken);

    private static string SelfPickPath(Gym gym) => $"{StudentsPath}/{gym.MemberId}/schedule/self-pick";

    private static Task<JsonElement> MineAsync(Gym gym) => GetJsonAsync(gym.Client, MySessionsPath, gym.MemberToken);

    private static Task<JsonElement> StudentAsync(Gym gym) => GetJsonAsync(gym.Client, $"{StudentsPath}/{gym.MemberId}/schedule", gym.TrainerToken);

    /// <summary>«Saturday 13:00:00 free» for each choice of the grid, in the API's order.</summary>
    private static List<string> Choices(JsonElement selfPick) =>
        selfPick.GetProperty("choices").EnumerateArray()
            .Select(choice => $"{choice.GetProperty("day").GetString()} {choice.GetProperty("start").GetString()} {(choice.GetProperty("full").GetBoolean() ? "full" : "free")}")
            .ToList();

    private static object Slot(DayOfWeek day, int hour) => new { day = day.ToString(), start = $"{hour:00}:00:00", end = $"{hour + 1:00}:00:00" };

    private static object Weekly(DayOfWeek day, int hour, int capacity, bool isVip = false) =>
        new { day = day.ToString(), start = $"{hour:00}:00:00", end = $"{hour + 1:00}:00:00", capacity, isVip };

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static HttpRequestMessage Send(HttpMethod method, string path, string token) => new HttpRequestMessage(method, path).WithBearer(token);

    private static Task<HttpResponseMessage> PostAsync(Gym gym, string path, string token) =>
        gym.Client.SendAsync(Send(HttpMethod.Post, path, token), TestContext.Current.CancellationToken);

    /// <summary>Sends <paramref name="body"/> as the trainer, or as <paramref name="token"/>'s account.</summary>
    private static Task<HttpResponseMessage> SendJsonAsync(Gym gym, HttpMethod method, string path, object body, string? token = null)
    {
        var request = Send(method, path, token ?? gym.TrainerToken);
        request.Content = JsonContent.Create(body);

        return gym.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string path, string token)
    {
        using var response = await client.SendAsync(Send(HttpMethod.Get, path, token), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await response.ReadJsonAsync();
    }

    private async Task<string> SignInAsync(HttpClient client, string phone)
    {
        using var signIn = await client.SignInWithCodeAsync(Fixture, phone);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await signIn.ReadJsonAsync()).GetProperty("access").GetProperty("accessToken").GetString()!;
    }

    private DateOnly Today() => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    /// <summary>The test host's scheduler (GymApiFactory), emptied of what earlier tests asked for.</summary>
    private RecordingScheduleRequestSmsScheduler Scheduler()
    {
        var scheduler = Fixture.Services.GetRequiredService<IScheduleRequestSmsScheduler>()
            .ShouldBeOfType<RecordingScheduleRequestSmsScheduler>();
        scheduler.Clear();

        return scheduler;
    }

    /// <summary>All SMS and the trainer's SMS about a pick on; every other kind off.</summary>
    private async Task TurnSmsOnAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = await db.SmsSettings.SingleAsync(TestContext.Current.CancellationToken);
        settings.Update(
            true,
            SmsKindSettings.Off,
            LowSessionsSettings.Off,
            SmsKindSettings.Off,
            SmsKindSettings.Off,
            ownerPhone: null,
            dailyReportEnabled: false,
            dailyReportPhone: null,
            dailyReportSendTime: SmsSettings.DefaultDailyReportSendTime,
            subscriptionReceiptEnabled: false,
            welcomeEnabled: false,
            welcomeBackEnabled: false,
            debtReminder: SmsKindSettings.Off,
            debtReminderMinAmount: null,
            absence: SmsKindSettings.Off,
            broadcastEnabled: false,
            trainerRequestEnabled: false, sessionCancelledEnabled: false, coachingPeriodEnding: SmsSettings.CoachingPeriodEndingAtStart,
            coachingWelcomeEnabled: false, renewalWelcomeEnabled: false, scheduleRequestEnabled: true, topStudentEnabled: false, walletChargeEnabled: false).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Moves every period <paramref name="daysBack"/> days back, as if accepted then.</summary>
    private async Task MovePeriodBackAsync(int daysBack)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE coaching_periods SET starts_on = starts_on - {daysBack}, ends_on = ends_on - {daysBack}",
            TestContext.Current.CancellationToken);
    }

    private async Task DeactivateAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.Members.SingleAsync(row => row.Id == memberId, TestContext.Current.CancellationToken);
        member.Deactivate();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Member> AddMemberAsync(string fullName, string phone)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed(fullName, phone);
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    /// <summary>A second trainer, signed in, with no student.</summary>
    private async Task<string> OtherTrainerTokenAsync(Gym gym)
    {
        const string otherTrainerPhone = "+989359998877";
        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Trainers.Add(Trainer.Create("مریم رضایی", otherTrainerPhone, new DateOnly(2026, 10, 1)).Value);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        return await SignInAsync(gym.Client, otherTrainerPhone);
    }

    /// <summary>The id of the trainer <see cref="OtherTrainerTokenAsync"/> added.</summary>
    private async Task<Guid> OtherTrainerIdAsync(Gym gym)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Trainers
            .Where(trainer => trainer.Id != gym.TrainerId)
            .Select(trainer => trainer.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The coaching period ends on <paramref name="lastDay"/>, as if it had been typed so.</summary>
    private async Task EndPeriodOnAsync(DateOnly lastDay)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE coaching_periods SET ends_on = {lastDay}",
            TestContext.Current.CancellationToken);
    }

    /// <summary>The weekly pattern, which the API starts tomorrow at the earliest, in force from today.</summary>
    private async Task StartPatternTodayAsync()
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE week_patterns SET starts_on = {Today()}",
            TestContext.Current.CancellationToken);
    }

    private async Task<Trainer> AddTrainerAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trainer = Trainer.Create("رضا محمدی", TrainerPhone, new DateOnly(2026, 10, 1)).Value;
        db.Trainers.Add(trainer);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return trainer;
    }

    private async Task<List<ScheduleRequest>> RequestsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ScheduleRequests
            .AsNoTracking()
            .OrderBy(request => request.CreatedAt)
            .ThenBy(request => request.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<FixedSchedule>> SchedulesAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().FixedSchedules
            .AsNoTracking()
            .Include(schedule => schedule.Slots)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private sealed record Gym(HttpClient Client, string TrainerToken, string MemberToken, Guid TrainerId, Guid MemberId);
}
