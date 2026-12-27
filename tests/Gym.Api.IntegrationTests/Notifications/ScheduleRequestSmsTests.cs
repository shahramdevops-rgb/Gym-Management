using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Notifications;
using Gym.Application.Notifications.SendScheduleRequestSms;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Trainers;
using Gym.Infrastructure.Calendar;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Gym.Api.IntegrationTests.Notifications;

/// <summary>
/// The trainer's SMS when a student sends the sessions they picked (BUSINESS_RULES.md §15 <i>The
/// student picks their sessions</i>, task 15.6d). Asked for by the pick (ScheduleRequestTests); the
/// job is made here as Hangfire would make it, on a clock each test chooses.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class ScheduleRequestSmsTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string MemberPhone = "+989121234567";
    private const string TrainerPhone = "+989351234567";

    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    private static readonly SmsRetrySchedule NoWait = new(3, [TimeSpan.Zero, TimeSpan.Zero]);

    private static readonly WeeklySlot Saturday13 = new(DayOfWeek.Saturday, new TimeOnly(13, 0), new TimeOnly(14, 0));

    [Fact]
    public async Task Queue_After22_WaitsFor10TheNextMorning()
    {
        var day = new DateOnly(2026, 12, 16);
        var requestId = Guid.CreateVersion7();
        var scheduler = Scheduler();
        await using var scope = Fixture.CreateScope();

        Queue(scope, At(day, 22, 30)).Queue(requestId);

        scheduler.Asked.ShouldHaveSingleItem().ShouldBe((requestId, (DateTimeOffset?)At(day.AddDays(1), 10, 0)));
    }

    [Fact]
    public async Task Handle_PickWaiting_SendsTheTrainerTheStudentsName()
    {
        await TurnOnAsync();
        var (member, trainer, link) = await StudentAsync();
        var request = await AddPickAsync(link);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(request.Id, sender, At(Today(), 12, 0));

        outcome.ShouldBe(ScheduleRequestSmsOutcome.Sent);
        var sent = sender.Requests.ShouldHaveSingleItem();
        sent.Receptor.ShouldBe(TrainerPhone);
        sent.Text.ShouldBe(SmsText.ForScheduleRequest("رضا محمدی", "علی کریمی"));
        var row = (await NotificationsAsync()).ShouldHaveSingleItem();
        row.Kind.ShouldBe(NotificationKind.ScheduleRequest);
        row.MemberId.ShouldBe(member.Id);
        row.TrainerId.ShouldBe(trainer.Id);
        row.ReportDate.ShouldBe(request.RequestedOn);
        row.Status.ShouldBe(NotificationStatus.Sent);
    }

    [Fact]
    public async Task Handle_PickTakenBackBeforeItWent_SendsNothing()
    {
        await TurnOnAsync();
        var (_, _, link) = await StudentAsync();
        var request = await AddPickAsync(link);
        await CancelAsync(request.Id);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(request.Id, sender, At(Today(), 12, 0));

        outcome.ShouldBe(ScheduleRequestSmsOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_SecondPickThatDay_ReachesTheAppOnly()
    {
        await TurnOnAsync();
        var (_, _, link) = await StudentAsync();
        var first = await AddPickAsync(link);
        (await HandleAsync(first.Id, new ScriptedSmsSender(), At(Today(), 12, 0))).ShouldBe(ScheduleRequestSmsOutcome.Sent);
        await CancelAsync(first.Id);
        var second = await AddPickAsync(link);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(second.Id, sender, At(Today(), 12, 5));

        outcome.ShouldBe(ScheduleRequestSmsOutcome.AlreadyWritten);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Handle_TurnedOffSinceThePick_SendsNothing()
    {
        await TurnOnAsync();
        var (_, _, link) = await StudentAsync();
        var request = await AddPickAsync(link);
        await TurnOnAsync(scheduleRequest: false);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(request.Id, sender, At(Today(), 12, 0));

        outcome.ShouldBe(ScheduleRequestSmsOutcome.Off);
        sender.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_RunAtNight_WaitsFor10()
    {
        await TurnOnAsync();
        var (_, _, link) = await StudentAsync();
        var request = await AddPickAsync(link);
        var scheduler = Scheduler();
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(request.Id, sender, At(Today(), 23, 0));

        outcome.ShouldBe(ScheduleRequestSmsOutcome.Deferred);
        sender.Requests.ShouldBeEmpty();
        scheduler.Asked.ShouldHaveSingleItem().At.ShouldBe(At(Today().AddDays(1), 10, 0));
    }

    [Fact]
    public async Task Database_SecondPickSmsForTheSameMemberTrainerAndDay_IsRefused()
    {
        var (member, trainer, _) = await StudentAsync();
        var day = Today();

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Notifications.Add(Notification.ForScheduleRequest(member.Id, trainer.Id, day, TrainerPhone, "متن"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Notifications.Add(Notification.ForScheduleRequest(member.Id, trainer.Id, day, TrainerPhone, "متن"));

        var refused = await Should.ThrowAsync<UniqueConstraintException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        refused.ConstraintName.ShouldBe(NotificationConstraints.OneScheduleRequestPerMemberTrainerAndDay);
    }

    [Fact]
    public async Task History_PickSms_IsNamedForTheTrainerWithNoMemberLink()
    {
        await TurnOnAsync();
        var (_, _, link) = await StudentAsync();
        var request = await AddPickAsync(link);
        await HandleAsync(request.Id, new ScriptedSmsSender(), At(Today(), 12, 0));
        var (client, token) = await OwnerClientAsync();

        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "/api/sms/messages?kind=ScheduleRequest").WithBearer(token),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("memberName").GetString().ShouldBe("رضا محمدی");
        row.GetProperty("memberId").ValueKind.ShouldBe(JsonValueKind.Null);
        row.GetProperty("recipient").GetString().ShouldBe(TrainerPhone);
    }

    // ---- Helpers ----

    private async Task<ScheduleRequestSmsOutcome> HandleAsync(Guid requestId, ScriptedSmsSender sender, DateTimeOffset at)
    {
        var (time, calendar) = Clock(at);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var handler = new SendScheduleRequestSmsHandler(
            db,
            calendar,
            time,
            sender,
            NoWait,
            new ScheduleRequestSms(db, calendar, Scheduler(clear: false), NullLogger<ScheduleRequestSms>.Instance),
            NullLogger<SendScheduleRequestSmsHandler>.Instance);

        return await handler.Handle(requestId, TestContext.Current.CancellationToken);
    }

    private ScheduleRequestSms Queue(AsyncServiceScope scope, DateTimeOffset at)
    {
        var (_, calendar) = Clock(at);

        return new ScheduleRequestSms(
            scope.ServiceProvider.GetRequiredService<IAppDbContext>(),
            calendar,
            Scheduler(clear: false),
            NullLogger<ScheduleRequestSms>.Instance);
    }

    private static (FakeTimeProvider Time, GymCalendar Calendar) Clock(DateTimeOffset at)
    {
        var time = new FakeTimeProvider(at);

        return (time, new GymCalendar(time, Options.Create(new GymCalendarOptions { TimeZone = "Asia/Tehran" })));
    }

    /// <summary>The test host's scheduler (GymApiFactory), emptied of what earlier tests asked for.</summary>
    private RecordingScheduleRequestSmsScheduler Scheduler(bool clear = true)
    {
        var scheduler = Fixture.Services.GetRequiredService<IScheduleRequestSmsScheduler>()
            .ShouldBeOfType<RecordingScheduleRequestSmsScheduler>();
        if (clear)
        {
            scheduler.Clear();
        }

        return scheduler;
    }

    /// <summary>All SMS and the trainer's SMS about a pick on, as the Owner would on the page; every other kind off.</summary>
    private async Task TurnOnAsync(bool scheduleRequest = true)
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
            coachingWelcomeEnabled: false, renewalWelcomeEnabled: false, scheduleRequestEnabled: scheduleRequest, topStudentEnabled: false, walletChargeEnabled: false).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(HttpClient Client, string Token)> OwnerClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    private DateOnly Today() => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    /// <summary>A member, a trainer, and the link between them with a period from today, the student let pick two a week.</summary>
    private async Task<(Member Member, Trainer Trainer, TrainerLink Link)> StudentAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed("علی کریمی", MemberPhone);
        var trainer = Trainer.Create("رضا محمدی", TrainerPhone, new DateOnly(2026, 10, 1)).Value;
        var request = TrainerRequest.Create(member.Id, trainer.Id, Today(), madeToday: 0).Value;
        var link = request.Accept(Today()).Value;
        link.AllowSelfPick(2).IsSuccess.ShouldBeTrue();
        db.Members.Add(member);
        db.Trainers.Add(trainer);
        db.TrainerRequests.Add(request);
        db.TrainerLinks.Add(link);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (member, trainer, link);
    }

    /// <summary>A pick waiting, sent today, as «ارسال برای مربی» saves it.</summary>
    private async Task<ScheduleRequest> AddPickAsync(TrainerLink link)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var request = ScheduleRequest.Create(link, [Saturday13], Today()).Value;
        db.ScheduleRequests.Add(request);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return request;
    }

    private async Task CancelAsync(Guid requestId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var request = await db.ScheduleRequests.SingleAsync(row => row.Id == requestId, TestContext.Current.CancellationToken);
        request.Cancel().IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<Notification>> NotificationsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Notifications
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A moment on <paramref name="day"/> at the given time on Tehran's clock.</summary>
    private static DateTimeOffset At(DateOnly day, int hour, int minute)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Unspecified);

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Tehran), TimeSpan.Zero);
    }
}
