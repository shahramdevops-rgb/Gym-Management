using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Notifications;
using Gym.Application.Notifications.SendCoachingWelcome;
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

using Npgsql;

namespace Gym.Api.IntegrationTests.Notifications;

/// <summary>
/// The member's SMS after they pick a trainer («ثبت انتخاب مربی») or ask for a renewal («ثبت درخواست
/// تمدید») on the site (BUSINESS_RULES.md §15, task 15.7r). The requests go through the API, which
/// asks the test host's recording scheduler; the job is then made as Hangfire would make it, on a
/// clock each test chooses.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class CoachingWelcomeSmsTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string MemberPhone = "+989121234567";
    private const string TrainerPhone = "+989351234567";

    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    private static readonly SmsRetrySchedule NoWait = new(3, [TimeSpan.Zero, TimeSpan.Zero]);

    // ---- Asked for by the request ----

    [Fact]
    public async Task RequestTrainer_CoachingWelcomeOn_AsksForTheMembersSms()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var scheduler = Scheduler();

        var requestId = await RequestTrainerAsync(gym);

        // The API runs on the real clock, so when is left to the fake-clock tests below: at night it
        // waits for 10:00, which this test would otherwise fail on between 22:00 and 08:00.
        var asked = scheduler.Asked.ShouldHaveSingleItem();
        asked.Kind.ShouldBe(NotificationKind.CoachingWelcome);
        asked.RequestId.ShouldBe(requestId);
    }

    [Fact]
    public async Task RequestTrainer_CoachingWelcomeOff_AsksForNothing()
    {
        await TurnOnAsync(coachingWelcome: false);
        var gym = await GymAsync();
        var scheduler = Scheduler();

        await RequestTrainerAsync(gym);

        scheduler.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task RequestTrainer_SameTrainerPressedTwice_AsksOnce()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var scheduler = Scheduler();

        await RequestTrainerAsync(gym);
        await RequestTrainerAsync(gym);

        scheduler.Asked.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RequestRenewal_RenewalWelcomeOn_AsksForTheMembersSms()
    {
        await TurnOnAsync();
        var gym = await LinkedGymAsync(days: 7);
        var scheduler = Scheduler();

        await AskRenewalAsync(gym);

        var asked = scheduler.Asked.ShouldHaveSingleItem();
        asked.Kind.ShouldBe(NotificationKind.RenewalWelcome);
        asked.RequestId.ShouldBe(await RenewalIdAsync());
    }

    [Fact]
    public async Task RequestRenewal_RenewalWelcomeOff_AsksForNothing()
    {
        await TurnOnAsync(renewalWelcome: false);
        var gym = await LinkedGymAsync(days: 7);
        var scheduler = Scheduler();

        await AskRenewalAsync(gym);

        scheduler.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Queue_After22_WaitsFor10TheNextMorning()
    {
        var day = new DateOnly(2026, 12, 16);
        var requestId = Guid.CreateVersion7();
        var scheduler = Scheduler();
        await using var scope = Fixture.CreateScope();

        Queue(scope, At(day, 22, 30)).Queue(NotificationKind.RenewalWelcome, requestId);

        scheduler.Asked.ShouldHaveSingleItem()
            .ShouldBe((NotificationKind.RenewalWelcome, requestId, (DateTimeOffset?)At(day.AddDays(1), 10, 0)));
    }

    // ---- The job ----

    [Fact]
    public async Task Handle_TrainerRequestWaiting_SendsTheMemberTheWelcome()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.Sent);
        var sent = sender.Requests.ShouldHaveSingleItem();
        sent.Receptor.ShouldBe(MemberPhone);
        sent.Text.ShouldBe(SmsText.ForCoachingWelcome("علی کریمی", "رضا محمدی"));
        var row = (await NotificationsAsync()).ShouldHaveSingleItem();
        row.Kind.ShouldBe(NotificationKind.CoachingWelcome);
        row.MemberId.ShouldBe(gym.MemberId);
        row.TrainerId.ShouldBe(gym.TrainerId);
        row.ReportDate.ShouldBe(Today());
        row.Status.ShouldBe(NotificationStatus.Sent);
    }

    [Fact]
    public async Task Handle_RenewalRequestWaiting_SendsTheMemberTheRenewalWelcome()
    {
        await TurnOnAsync();
        var gym = await LinkedGymAsync(days: 7);
        await AskRenewalAsync(gym);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.RenewalWelcome, await RenewalIdAsync(), sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.Sent);
        var sent = sender.Requests.ShouldHaveSingleItem();
        sent.Receptor.ShouldBe(MemberPhone);
        sent.Text.ShouldBe(SmsText.ForRenewalWelcome("علی کریمی", "رضا محمدی"));
        var row = (await NotificationsAsync()).Single(notification => notification.Kind == NotificationKind.RenewalWelcome);
        row.MemberId.ShouldBe(gym.MemberId);
        row.TrainerId.ShouldBe(gym.TrainerId);
        row.ReportDate.ShouldBe(Today());
    }

    [Fact]
    public async Task Handle_TrainerRequestTakenBackBeforeItWent_SendsNothing()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        using var cancelled = await PostAsync(gym, "/api/site/coaching/my-trainer/cancel-request", gym.MemberToken);
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_TrainerAcceptedBeforeItWent_SendsNothing()
    {
        // A request made at night waits for 10:00; the trainer may answer it first.
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        using var accepted = await SendJsonAsync(gym, $"/api/site/coaching/requests/{requestId}/accept", new { days = 30 }, gym.TrainerToken);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_RenewalTakenBackBeforeItWent_SendsNothing()
    {
        await TurnOnAsync();
        var gym = await LinkedGymAsync(days: 7);
        await AskRenewalAsync(gym);
        var renewalId = await RenewalIdAsync();
        using var cancelled = await PostAsync(gym, "/api/site/coaching/my-trainer/renewal-request/cancel", gym.MemberToken);
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.RenewalWelcome, renewalId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_SecondRenewalThatDay_CostsNothingMore()
    {
        await TurnOnAsync();
        var gym = await LinkedGymAsync(days: 7);
        await AskRenewalAsync(gym);
        (await HandleAsync(NotificationKind.RenewalWelcome, await RenewalIdAsync(), new ScriptedSmsSender(), At(Today(), 12, 0)))
            .ShouldBe(CoachingWelcomeOutcome.Sent);
        using var cancelled = await PostAsync(gym, "/api/site/coaching/my-trainer/renewal-request/cancel", gym.MemberToken);
        await AskRenewalAsync(gym);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.RenewalWelcome, await RenewalIdAsync(), sender, At(Today(), 12, 5));

        outcome.ShouldBe(CoachingWelcomeOutcome.AlreadyWritten);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).Count(notification => notification.Kind == NotificationKind.RenewalWelcome).ShouldBe(1);
    }

    [Fact]
    public async Task Handle_TurnedOffSinceTheRequest_SendsNothing()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        await TurnOnAsync(coachingWelcome: false);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.Off);
        sender.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_TrainerStoppedSinceTheRequest_SendsNothing()
    {
        // §15: only while the trainer is still a trainer.
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        var (owner, ownerToken) = await OwnerClientAsync();
        using var stopped = await owner.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, $"/api/trainers/{gym.TrainerId}/stop").WithBearer(ownerToken),
            TestContext.Current.CancellationToken);
        stopped.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_MemberDeactivatedSinceTheRequest_SendsNothing()
    {
        // §15: only while the member is still active.
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var member = await db.Members.SingleAsync(row => row.Id == gym.MemberId, TestContext.Current.CancellationToken);
            member.Deactivate();
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_RowLeftPendingByAStoppedJob_MarksItUnknownAndSendsNothing()
    {
        // A Hangfire retry after a job that stopped between writing the row and sending must not send twice.
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Notifications.Add(Notification.ForCoachingWelcome(
                NotificationKind.CoachingWelcome, gym.MemberId, gym.TrainerId, Today(), MemberPhone, "متن"));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.Interrupted);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldHaveSingleItem().Status.ShouldBe(NotificationStatus.Unknown);
    }

    [Fact]
    public async Task Handle_EveryTryFails_GivesUpAndIsFailed()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        var mayPass = new SmsSendResult(SmsSendOutcome.RetryableFailure, ErrorCode: 409);
        var sender = new ScriptedSmsSender(mayPass, mayPass, mayPass);

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.Failed);
        sender.Requests.Count.ShouldBe(NoWait.MaxAttempts);
        (await NotificationsAsync()).ShouldHaveSingleItem().Status.ShouldBe(NotificationStatus.Failed);
    }

    [Fact]
    public async Task Handle_RunAtNight_WaitsFor10()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        var scheduler = Scheduler();
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(NotificationKind.CoachingWelcome, requestId, sender, At(Today(), 23, 0));

        outcome.ShouldBe(CoachingWelcomeOutcome.Deferred);
        sender.Requests.ShouldBeEmpty();
        scheduler.Asked.ShouldHaveSingleItem().At.ShouldBe(At(Today().AddDays(1), 10, 0));
    }

    [Fact]
    public async Task Database_SecondCoachingWelcomeForTheSameMemberTrainerAndDay_IsRefused()
    {
        var member = await AddMemberAsync();
        var trainer = await AddTrainerAsync();
        var day = Today();

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Notifications.Add(Notification.ForCoachingWelcome(NotificationKind.CoachingWelcome, member.Id, trainer.Id, day, MemberPhone, "متن"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        // The other kind, the same day, is its own message.
        db.Notifications.Add(Notification.ForCoachingWelcome(NotificationKind.RenewalWelcome, member.Id, trainer.Id, day, MemberPhone, "متن"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        db.Notifications.Add(Notification.ForCoachingWelcome(NotificationKind.CoachingWelcome, member.Id, trainer.Id, day, MemberPhone, "متن"));
        var refused = await Should.ThrowAsync<UniqueConstraintException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        refused.ConstraintName.ShouldBe(NotificationConstraints.OneCoachingWelcomePerMemberTrainerAndDay);
    }

    [Fact]
    public async Task Database_SecondRenewalWelcomeForTheSameMemberTrainerAndDay_IsRefused()
    {
        var member = await AddMemberAsync();
        var trainer = await AddTrainerAsync();
        var day = Today();

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Notifications.Add(Notification.ForCoachingWelcome(NotificationKind.RenewalWelcome, member.Id, trainer.Id, day, MemberPhone, "متن"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        db.Notifications.Add(Notification.ForCoachingWelcome(NotificationKind.RenewalWelcome, member.Id, trainer.Id, day, MemberPhone, "متن"));
        var refused = await Should.ThrowAsync<UniqueConstraintException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        refused.ConstraintName.ShouldBe(NotificationConstraints.OneRenewalWelcomePerMemberTrainerAndDay);
    }

    [Fact]
    public async Task Database_WelcomeWithoutItsTrainer_IsRefused()
    {
        var member = await AddMemberAsync();

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var refused = await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO notifications (id, created_at, kind, recipient, member_id, report_date, text, status, attempts, auto_resends)
            VALUES ({Guid.CreateVersion7()}, now(), 'RenewalWelcome', {MemberPhone}, {member.Id}, {Today()}, 'متن', 'Pending', 0, 0)
            """,
            TestContext.Current.CancellationToken));
        refused.SqlState.ShouldBe("23514");
        refused.ConstraintName.ShouldBe(NotificationConstraints.TrainerOnlyForCoachingRequests);
    }

    // ---- In the history ----

    [Fact]
    public async Task History_CoachingWelcome_IsNamedForTheMemberWithTheirLink()
    {
        await TurnOnAsync();
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        await HandleAsync(NotificationKind.CoachingWelcome, requestId, new ScriptedSmsSender(), At(Today(), 12, 0));
        var (client, token) = await OwnerClientAsync();

        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "/api/sms/messages?kind=CoachingWelcome").WithBearer(token),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("memberName").GetString().ShouldBe("علی کریمی");
        row.GetProperty("memberId").GetGuid().ShouldBe(gym.MemberId);
        row.GetProperty("recipient").GetString().ShouldBe(MemberPhone);
    }

    // ---- Helpers ----

    /// <summary>A member and a trainer, both signed in, not linked.</summary>
    private sealed record Gym(HttpClient Client, string MemberToken, string TrainerToken, Guid MemberId, Guid TrainerId);

    private async Task<Gym> GymAsync()
    {
        var member = await AddMemberAsync();
        var trainer = await AddTrainerAsync();
        var client = Fixture.CreateClient();

        return new Gym(client, await SignInAsync(client, MemberPhone), await SignInAsync(client, TrainerPhone), member.Id, trainer.Id);
    }

    /// <summary>The member is the trainer's student from today, for <paramref name="days"/> days.</summary>
    private async Task<Gym> LinkedGymAsync(int days)
    {
        var gym = await GymAsync();
        var requestId = await RequestTrainerAsync(gym);
        using var accepted = await SendJsonAsync(gym, $"/api/site/coaching/requests/{requestId}/accept", new { days }, gym.TrainerToken);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);

        return gym;
    }

    private static async Task<Guid> RequestTrainerAsync(Gym gym)
    {
        using var response = await SendJsonAsync(gym, "/api/site/coaching/my-trainer/request", new { trainerId = gym.TrainerId }, gym.MemberToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await response.ReadJsonAsync()).GetProperty("request").GetProperty("requestId").GetGuid();
    }

    private static async Task AskRenewalAsync(Gym gym)
    {
        using var asked = await PostAsync(gym, "/api/site/coaching/my-trainer/renewal-request", gym.MemberToken);
        asked.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<Guid> RenewalIdAsync()
    {
        await using var scope = Fixture.CreateScope();

        return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().RenewalRequests
                .AsNoTracking()
                .ToListAsync(TestContext.Current.CancellationToken))
            .OrderBy(request => request.CreatedAt)
            .Last()
            .Id;
    }

    private static Task<HttpResponseMessage> PostAsync(Gym gym, string path, string token) =>
        gym.Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, path).WithBearer(token), TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> SendJsonAsync(Gym gym, string path, object body, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path).WithBearer(token);
        request.Content = JsonContent.Create(body);

        return gym.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<CoachingWelcomeOutcome> HandleAsync(NotificationKind kind, Guid requestId, ScriptedSmsSender sender, DateTimeOffset at)
    {
        var (time, calendar) = Clock(at);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var handler = new SendCoachingWelcomeHandler(
            db,
            calendar,
            time,
            sender,
            NoWait,
            new CoachingWelcomeSms(db, calendar, Scheduler(clear: false), NullLogger<CoachingWelcomeSms>.Instance),
            NullLogger<SendCoachingWelcomeHandler>.Instance);

        return await handler.Handle(kind, requestId, TestContext.Current.CancellationToken);
    }

    private CoachingWelcomeSms Queue(AsyncServiceScope scope, DateTimeOffset at)
    {
        var (_, calendar) = Clock(at);

        return new CoachingWelcomeSms(
            scope.ServiceProvider.GetRequiredService<IAppDbContext>(),
            calendar,
            Scheduler(clear: false),
            NullLogger<CoachingWelcomeSms>.Instance);
    }

    private static (FakeTimeProvider Time, GymCalendar Calendar) Clock(DateTimeOffset at)
    {
        var time = new FakeTimeProvider(at);

        return (time, new GymCalendar(time, Options.Create(new GymCalendarOptions { TimeZone = "Asia/Tehran" })));
    }

    /// <summary>The test host's scheduler (GymApiFactory), emptied of what earlier tests asked for.</summary>
    private RecordingCoachingWelcomeSmsScheduler Scheduler(bool clear = true)
    {
        var scheduler = Fixture.Services.GetRequiredService<ICoachingWelcomeSmsScheduler>()
            .ShouldBeOfType<RecordingCoachingWelcomeSmsScheduler>();
        if (clear)
        {
            scheduler.Clear();
        }

        return scheduler;
    }

    /// <summary>All SMS and the member's two after a coaching request on, as the Owner would on the page; every other kind off.</summary>
    private async Task TurnOnAsync(bool coachingWelcome = true, bool renewalWelcome = true)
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
            trainerRequestEnabled: false,
            sessionCancelledEnabled: false,
            coachingPeriodEnding: SmsSettings.CoachingPeriodEndingAtStart,
            coachingWelcomeEnabled: coachingWelcome,
            renewalWelcomeEnabled: renewalWelcome, scheduleRequestEnabled: false, topStudentEnabled: false, walletChargeEnabled: false).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(HttpClient Client, string Token)> OwnerClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    private async Task<string> SignInAsync(HttpClient client, string phone)
    {
        using var signIn = await client.SignInWithCodeAsync(Fixture, phone);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await signIn.ReadJsonAsync()).GetProperty("access").GetProperty("accessToken").GetString()!;
    }

    private DateOnly Today() => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    private async Task<Member> AddMemberAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed("علی کریمی", MemberPhone);
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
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
