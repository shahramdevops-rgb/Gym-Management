using System.Net;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Notifications;
using Gym.Application.Notifications.SendTopStudentSms;
using Gym.Domain.Coaching;
using Gym.Domain.Common;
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
/// The SMS of a month's first student (BUSINESS_RULES.md §15 <i>The month's top students</i>, task
/// 15.7t). Asked for by the night's announcement (TopStudentsTests); the job is made here as
/// Hangfire would make it, on a clock each test chooses. The places are written straight in, as the
/// announcement keeps them, for آبان 1405, told on 1 آذر.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class TopStudentSmsTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string MemberPhone = "+989121234567";
    private const string OtherMemberPhone = "+989121234568";
    private const string TrainerPhone = "+989351234567";

    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    private static readonly SmsRetrySchedule NoWait = new(3, [TimeSpan.Zero, TimeSpan.Zero]);

    private static readonly JalaliMonth Aban = new(1405, 8);

    private static readonly DateOnly AnnouncedOn = Aban.Next().FirstDay;

    [Fact]
    public async Task Queue_AtTheNightsAnnouncement_WaitsFor10ThatMorning()
    {
        var id = Guid.CreateVersion7();
        var scheduler = Scheduler();
        await using var scope = Fixture.CreateScope();

        Queue(scope, At(AnnouncedOn, 0, 30)).Queue(id);

        scheduler.Asked.ShouldHaveSingleItem().ShouldBe((id, (DateTimeOffset?)At(AnnouncedOn, 10, 0)));
    }

    [Fact]
    public async Task QueueAsync_TwoSharingTheFirstPlace_QueuesBoth()
    {
        await TurnOnAsync();
        var (member, other, trainer) = await PeopleAsync();
        var first = await KeepAsync(member.Id, trainer.Id, place: 1);
        var alsoFirst = await KeepAsync(other.Id, trainer.Id, place: 1);
        var scheduler = Scheduler();
        await using var scope = Fixture.CreateScope();

        await Queue(scope, At(AnnouncedOn, 0, 30)).QueueAsync([first, alsoFirst], TestContext.Current.CancellationToken);

        scheduler.Asked.Select(asked => asked.SubscriptionId).ShouldBe([first, alsoFirst]);
    }

    [Fact]
    public async Task QueueAsync_Off_QueuesNothing()
    {
        await TurnOnAsync(topStudent: false);
        var scheduler = Scheduler();
        await using var scope = Fixture.CreateScope();

        await Queue(scope, At(AnnouncedOn, 0, 30)).QueueAsync([Guid.CreateVersion7()], TestContext.Current.CancellationToken);

        scheduler.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_FirstPlace_SendsTheMemberTheirMonthAndShare()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1, sessions: 25, onTime: 23);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 10, 0));

        outcome.ShouldBe(TopStudentSmsOutcome.Sent);
        var sent = sender.Requests.ShouldHaveSingleItem();
        sent.Receptor.ShouldBe(MemberPhone);
        sent.Text.ShouldBe(SmsText.ForTopStudent("علی کریمی", "رضا محمدی", 8, 92));
        var row = (await NotificationsAsync()).ShouldHaveSingleItem();
        row.Kind.ShouldBe(NotificationKind.TopStudent);
        row.MemberId.ShouldBe(member.Id);
        row.TrainerId.ShouldBe(trainer.Id);
        row.ReportDate.ShouldBe(Aban.FirstDay);
        row.Status.ShouldBe(NotificationStatus.Sent);
    }

    [Fact]
    public async Task Handle_SecondPlace_SendsNothing()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 2);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 10, 0));

        outcome.ShouldBe(TopStudentSmsOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_SeenOnTheHome_StillSends()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1, seen: true);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 10, 0));

        outcome.ShouldBe(TopStudentSmsOutcome.Sent);
        sender.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Handle_SecondJobForTheSameMonth_SendsOnce()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1);
        (await HandleAsync(id, new ScriptedSmsSender(), At(AnnouncedOn, 10, 0))).ShouldBe(TopStudentSmsOutcome.Sent);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 10, 5));

        outcome.ShouldBe(TopStudentSmsOutcome.AlreadyWritten);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Handle_TurnedOffSinceTheAnnouncement_SendsNothing()
    {
        await TurnOnAsync(topStudent: false);
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 10, 0));

        outcome.ShouldBe(TopStudentSmsOutcome.Off);
        sender.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_RunAtNight_WaitsFor10()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1);
        var scheduler = Scheduler();
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 23, 0));

        outcome.ShouldBe(TopStudentSmsOutcome.Deferred);
        sender.Requests.ShouldBeEmpty();
        scheduler.Asked.ShouldHaveSingleItem().At.ShouldBe(At(AnnouncedOn.AddDays(1), 10, 0));
    }

    [Fact]
    public async Task Handle_MemberDeactivated_SendsNothing()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1);
        await DeactivateAsync(member.Id);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(id, sender, At(AnnouncedOn, 10, 0));

        outcome.ShouldBe(TopStudentSmsOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Database_SecondSmsForTheSameMemberTrainerAndMonth_IsRefused()
    {
        var (member, _, trainer) = await PeopleAsync();

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Notifications.Add(Notification.ForTopStudent(member.Id, trainer.Id, Aban.FirstDay, MemberPhone, "متن"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Notifications.Add(Notification.ForTopStudent(member.Id, trainer.Id, Aban.FirstDay, MemberPhone, "متن"));

        var refused = await Should.ThrowAsync<UniqueConstraintException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        refused.ConstraintName.ShouldBe(NotificationConstraints.OneTopStudentPerMemberTrainerAndMonth);
    }

    [Fact]
    public async Task History_TopStudentSms_IsNamedForTheMember()
    {
        await TurnOnAsync();
        var (member, _, trainer) = await PeopleAsync();
        var id = await KeepAsync(member.Id, trainer.Id, place: 1);
        await HandleAsync(id, new ScriptedSmsSender(), At(AnnouncedOn, 10, 0));
        var (client, token) = await OwnerClientAsync();

        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "/api/sms/messages?kind=TopStudent").WithBearer(token),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("memberName").GetString().ShouldBe("علی کریمی");
        row.GetProperty("memberId").GetGuid().ShouldBe(member.Id);
        row.GetProperty("recipient").GetString().ShouldBe(MemberPhone);
    }

    // ---- Helpers ----

    private async Task<TopStudentSmsOutcome> HandleAsync(Guid topStudentId, ScriptedSmsSender sender, DateTimeOffset at)
    {
        var (time, calendar) = Clock(at);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var handler = new SendTopStudentSmsHandler(
            db,
            calendar,
            time,
            sender,
            NoWait,
            new TopStudentSms(db, calendar, Scheduler(clear: false), NullLogger<TopStudentSms>.Instance),
            NullLogger<SendTopStudentSmsHandler>.Instance);

        return await handler.Handle(topStudentId, TestContext.Current.CancellationToken);
    }

    private TopStudentSms Queue(AsyncServiceScope scope, DateTimeOffset at)
    {
        var (_, calendar) = Clock(at);

        return new TopStudentSms(
            scope.ServiceProvider.GetRequiredService<IAppDbContext>(),
            calendar,
            Scheduler(clear: false),
            NullLogger<TopStudentSms>.Instance);
    }

    private static (FakeTimeProvider Time, GymCalendar Calendar) Clock(DateTimeOffset at)
    {
        var time = new FakeTimeProvider(at);

        return (time, new GymCalendar(time, Options.Create(new GymCalendarOptions { TimeZone = "Asia/Tehran" })));
    }

    /// <summary>The test host's scheduler (GymApiFactory), emptied of what earlier tests asked for.</summary>
    private RecordingTopStudentSmsScheduler Scheduler(bool clear = true)
    {
        var scheduler = Fixture.Services.GetRequiredService<ITopStudentSmsScheduler>()
            .ShouldBeOfType<RecordingTopStudentSmsScheduler>();
        if (clear)
        {
            scheduler.Clear();
        }

        return scheduler;
    }

    /// <summary>All SMS and the month's first student's on, as the Owner would on the page; every other kind off.</summary>
    private async Task TurnOnAsync(bool topStudent = true)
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
            coachingWelcomeEnabled: false,
            renewalWelcomeEnabled: false,
            scheduleRequestEnabled: false,
            topStudentEnabled: topStudent,
            walletChargeEnabled: false).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(HttpClient Client, string Token)> OwnerClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    /// <summary>Two members and a trainer; no link is needed, the place names them all.</summary>
    private async Task<(Member Member, Member Other, Trainer Trainer)> PeopleAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed("علی کریمی", MemberPhone);
        var other = TestMembers.Seed("سارا احمدی", OtherMemberPhone);
        var trainer = Trainer.Create("رضا محمدی", TrainerPhone, new DateOnly(2026, 10, 1)).Value;
        db.Members.AddRange(member, other);
        db.Trainers.Add(trainer);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (member, other, trainer);
    }

    /// <summary>A place in آبان, as the announcement on 1 آذر keeps it.</summary>
    private async Task<Guid> KeepAsync(Guid memberId, Guid trainerId, int place, int sessions = 25, int onTime = 23, bool seen = false)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = MonthlyTopStudent.Create(trainerId, Aban, new RankedStudent(memberId, place, sessions, onTime, Absent: 0), AnnouncedOn);
        if (seen)
        {
            row.MarkSeen(At(AnnouncedOn, 8, 0));
        }

        db.MonthlyTopStudents.Add(row);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return row.Id;
    }

    private async Task DeactivateAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.Members.SingleAsync(row => row.Id == memberId, TestContext.Current.CancellationToken);
        member.Deactivate();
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
