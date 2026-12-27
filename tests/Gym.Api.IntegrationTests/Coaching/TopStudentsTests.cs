using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Coaching.AnnounceTopStudents;
using Gym.Application.Coaching.GetTopStudents;
using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Notifications.SendTopStudentSms;
using Gym.Domain.Attendances;
using Gym.Domain.Coaching;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Subscriptions;
using Gym.Domain.Trainers;
using Gym.Infrastructure.Calendar;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Gym.Api.IntegrationTests.Coaching;

/// <summary>
/// «برترهای ماه» (BUSINESS_RULES.md §15 <i>The month's top students</i>, task 15.7t): the trainer's
/// top three of a Jalali month, the nightly run that tells them, and the member's card.
/// </summary>
/// <remarks>
/// The API's clock is the real one, and sessions and schedules are made from tomorrow on, so the
/// month read is the one around two weeks from now, and the handlers are asked on a clock set inside
/// it or after it (as PresenceTests does). Four students, every day at 13:00: Ali comes on time
/// every day, Sara is late once, Mina misses two days, Reza is late three times.
/// </remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class TopStudentsTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string TrainerPhone = "+989351234567";
    private const string TopStudentsPath = "/api/site/coaching/top-students";
    private const string MyTopPlacesPath = "/api/site/coaching/my-top-places";

    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    private static readonly (string Name, string Phone)[] Students =
    [
        ("علی کریمی", "+989121234561"),
        ("سارا احمدی", "+989121234562"),
        ("مینا رضایی", "+989121234563"),
        ("رضا نوری", "+989121234564"),
    ];

    // ---- The trainer's «برترهای ماه» ----

    [Fact]
    public async Task TopStudents_MonthOver_RankedByTheShareOnTime()
    {
        var gym = await GymAsync();

        var top = await TopAsync(gym, At(gym.Month.Next().FirstDay, 10, 0));

        (top.Year, top.Month, top.IsOver, top.Announced).ShouldBe((gym.Month.Year, gym.Month.Month, true, false));
        var n = gym.Dates.Count;
        top.Students.Select(row => (row.FullName, row.Place, row.Sessions, row.OnTime, row.IsStudent)).ShouldBe([
            ("علی کریمی", 1, n, n, true),
            ("سارا احمدی", 2, n, n - 1, true),
            ("مینا رضایی", 3, n, n - 2, true),
        ]);
        top.Students[1].Percent.ShouldBe(TopStudents.Percent(n - 1, n));
    }

    [Fact]
    public async Task TopStudents_ThisMonth_WorkedOutUpToToday()
    {
        // The month's last day, after the session: still the month now, so «تا امروز».
        var gym = await GymAsync();

        var top = await TopAsync(gym, At(gym.Month.LastDay, 20, 0));

        (top.IsOver, top.Announced).ShouldBe((false, false));
        top.Students.Select(row => row.FullName).ShouldBe(["علی کریمی", "سارا احمدی", "مینا رضایی"]);
    }

    [Fact]
    public async Task TopStudents_LinkEndedOnTheMonthsLastDay_LeftOut()
    {
        // Only the trainer's students at the month's end.
        var gym = await GymAsync();
        await EndLinkOnAsync(gym.MemberIds[0], gym.Month.LastDay);

        var top = await TopAsync(gym, At(gym.Month.Next().FirstDay, 10, 0));

        top.Students.Select(row => (row.FullName, row.Place)).ShouldBe([("سارا احمدی", 1), ("مینا رضایی", 2), ("رضا نوری", 3)]);
    }

    [Fact]
    public async Task TopStudents_MemberTheDeskDeactivated_LeftOutAndTheNextMoveUp()
    {
        // Ali would be first, but would get no card and no SMS (decided by the developer, 1405/09/26).
        var gym = await GymAsync();
        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ali = await db.Members.SingleAsync(member => member.Id == gym.MemberIds[0], TestContext.Current.CancellationToken);
            ali.Deactivate();
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var top = await TopAsync(gym, At(gym.Month.Next().FirstDay, 10, 0));

        top.Students.Select(row => (row.FullName, row.Place)).ShouldBe([("سارا احمدی", 1), ("مینا رضایی", 2), ("رضا نوری", 3)]);
    }

    [Fact]
    public async Task TopStudents_MonthAnnounced_ReadsWhatTheStudentsWereTold()
    {
        // Told on the first night; the link ending afterwards changes nothing of what was told.
        var gym = await GymAsync();
        (await AnnounceAsync(At(gym.Month.Next().FirstDay, 0, 30))).ShouldBe(3);
        await EndLinkOnAsync(gym.MemberIds[0], gym.Month.LastDay);

        var top = await TopAsync(gym, At(gym.Month.Next().FirstDay, 10, 0));

        top.Announced.ShouldBeTrue();
        top.Students.Select(row => (row.FullName, row.Place, row.IsStudent)).ShouldBe([
            ("علی کریمی", 1, false),
            ("سارا احمدی", 2, true),
            ("مینا رضایی", 3, true),
        ]);
    }

    [Fact]
    public async Task TopStudents_NextMonth_Returns400()
    {
        var gym = await GymAsync(withVisits: false);
        var next = JalaliMonth.Of(Today()).Next();

        using var response = await GetAsync(gym.Client, $"{TopStudentsPath}?year={next.Year}&month={next.Month}", gym.TrainerToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).ShouldBe(CoachingErrors.TopStudentsMonthInvalid.Code);
    }

    [Fact]
    public async Task TopStudents_Month13_Returns400()
    {
        var gym = await GymAsync(withVisits: false);

        using var response = await GetAsync(gym.Client, $"{TopStudentsPath}?year=1405&month=13", gym.TrainerToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).ShouldBe(CoachingErrors.TopStudentsMonthInvalid.Code);
    }

    [Fact]
    public async Task TopStudents_ThisMonthOverHttp_Returns200NotOver()
    {
        var gym = await GymAsync(withVisits: false);
        var month = JalaliMonth.Of(Today());

        using var response = await GetAsync(gym.Client, $"{TopStudentsPath}?year={month.Year}&month={month.Month}", gym.TrainerToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("isOver").GetBoolean().ShouldBeFalse();
        body.GetProperty("students").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task TopStudents_AsMember_Returns403()
    {
        var gym = await GymAsync(withVisits: false);
        var month = JalaliMonth.Of(Today());

        using var response = await GetAsync(gym.Client, $"{TopStudentsPath}?year={month.Year}&month={month.Month}", gym.MemberTokens[0]);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- The nightly run ----

    [Fact]
    public async Task Announce_FirstNightOfTheNextMonth_KeepsTheTopThreeAndTheRun()
    {
        var gym = await GymAsync();
        var firstNight = gym.Month.Next().FirstDay;

        (await AnnounceAsync(At(firstNight, 0, 30))).ShouldBe(3);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.MonthlyTopStudents.AsNoTracking().OrderBy(row => row.Place).ToListAsync(TestContext.Current.CancellationToken);
        rows.Select(row => (row.MemberId, row.Place)).ShouldBe([(gym.MemberIds[0], 1), (gym.MemberIds[1], 2), (gym.MemberIds[2], 3)]);
        rows.ShouldAllBe(row => row.TrainerId == gym.TrainerId && row.Year == gym.Month.Year && row.Month == gym.Month.Month
            && row.AnnouncedOn == firstNight && row.SeenAt == null);
        (await db.TopStudentsRuns.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken))
            .ShouldSatisfyAllConditions(run => run.Year.ShouldBe(gym.Month.Year), run => run.Month.ShouldBe(gym.Month.Month));
    }

    [Fact]
    public async Task Announce_Twice_TellsTheMonthOnce()
    {
        var gym = await GymAsync();

        (await AnnounceAsync(At(gym.Month.Next().FirstDay, 0, 30))).ShouldBe(3);
        (await AnnounceAsync(At(gym.Month.Next().FirstDay.AddDays(1), 0, 30))).ShouldBe(0);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.MonthlyTopStudents.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(3);
        (await db.TopStudentsRuns.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    [Fact]
    public async Task Announce_MissedFirstNight_MadeUpWithinTheFirstWeek()
    {
        var gym = await GymAsync();

        (await AnnounceAsync(At(gym.Month.Next().FirstDay.AddDays(TopStudents.AnnounceWithinDays - 1), 0, 30))).ShouldBe(3);
    }

    [Fact]
    public async Task Announce_AfterTheFirstWeek_TellsNothing()
    {
        var gym = await GymAsync();

        (await AnnounceAsync(At(gym.Month.Next().FirstDay.AddDays(TopStudents.AnnounceWithinDays), 0, 30))).ShouldBe(0);

        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().TopStudentsRuns.AnyAsync(TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task Announce_TopStudentSmsOn_QueuesTheFirstOnlyFor10ThatMorning()
    {
        var gym = await GymAsync();
        await TurnTopStudentSmsOnAsync();
        var scheduler = Scheduler();
        var firstNight = gym.Month.Next().FirstDay;

        (await AnnounceAsync(At(firstNight, 0, 30))).ShouldBe(3);

        await using var scope = Fixture.CreateScope();
        var first = await scope.ServiceProvider.GetRequiredService<AppDbContext>().MonthlyTopStudents.AsNoTracking()
            .SingleAsync(row => row.Place == 1, TestContext.Current.CancellationToken);
        first.MemberId.ShouldBe(gym.MemberIds[0]);
        scheduler.Asked.ShouldHaveSingleItem().ShouldBe((first.Id, (DateTimeOffset?)At(firstNight, 10, 0)));
    }

    [Fact]
    public async Task Announce_TopStudentSmsOff_QueuesNothing()
    {
        var gym = await GymAsync();
        var scheduler = Scheduler();

        (await AnnounceAsync(At(gym.Month.Next().FirstDay, 0, 30))).ShouldBe(3);

        scheduler.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Announce_NobodyToRank_StillMarksTheMonthTold()
    {
        // A month with no trainer's student to rank is told once all the same: nobody is told later.
        var gym = await GymAsync(withVisits: false);

        (await AnnounceAsync(At(gym.Month.Next().FirstDay, 0, 30))).ShouldBe(0);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.TopStudentsRuns.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
        (await db.MonthlyTopStudents.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    // ---- The member's card ----

    [Fact]
    public async Task MyTopPlaces_Told_ShowsTheMonthPlaceAndShare()
    {
        var gym = await GymAsync(withVisits: false);
        var month = JalaliMonth.Of(Today()).Previous();
        await KeepAsync(gym, gym.MemberIds[0], month, place: 1, sessions: 13, onTime: 12, announcedOn: Today());

        using var response = await GetAsync(gym.Client, MyTopPlacesPath, gym.MemberTokens[0]);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var item = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("year").GetInt32().ShouldBe(month.Year);
        item.GetProperty("month").GetInt32().ShouldBe(month.Month);
        item.GetProperty("place").GetInt32().ShouldBe(1);
        item.GetProperty("percent").GetInt32().ShouldBe(92);
        item.GetProperty("trainerName").GetString().ShouldBe("رضا محمدی");
    }

    [Fact]
    public async Task MyTopPlaces_Seen_LeavesTheCard()
    {
        var gym = await GymAsync(withVisits: false);
        var id = await KeepAsync(gym, gym.MemberIds[0], JalaliMonth.Of(Today()).Previous(), place: 2, sessions: 10, onTime: 9, announcedOn: Today());

        var seen = new HttpRequestMessage(HttpMethod.Post, $"{MyTopPlacesPath}/seen").WithBearer(gym.MemberTokens[0]);
        seen.Content = JsonContent.Create(new { ids = new[] { id } });
        using var response = await gym.Client.SendAsync(seen, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("items").GetArrayLength().ShouldBe(0);
        using var again = await GetAsync(gym.Client, MyTopPlacesPath, gym.MemberTokens[0]);
        (await again.ReadJsonAsync()).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task MyTopPlaces_AnotherMembersId_PassedOver()
    {
        var gym = await GymAsync(withVisits: false);
        var month = JalaliMonth.Of(Today()).Previous();
        var othersId = await KeepAsync(gym, gym.MemberIds[1], month, place: 2, sessions: 10, onTime: 9, announcedOn: Today());

        var seen = new HttpRequestMessage(HttpMethod.Post, $"{MyTopPlacesPath}/seen").WithBearer(gym.MemberTokens[0]);
        seen.Content = JsonContent.Create(new { ids = new[] { othersId } });
        using (var response = await gym.Client.SendAsync(seen, TestContext.Current.CancellationToken))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var theirs = await GetAsync(gym.Client, MyTopPlacesPath, gym.MemberTokens[1]);
        (await theirs.ReadJsonAsync()).GetProperty("items").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task MyTopPlaces_Told30DaysAgo_NotShown()
    {
        var gym = await GymAsync(withVisits: false);
        await KeepAsync(gym, gym.MemberIds[0], JalaliMonth.Of(Today().AddDays(-75)), place: 1, sessions: 10, onTime: 10, announcedOn: Today().AddDays(-CoachingNews.ShownForDays));

        using var response = await GetAsync(gym.Client, MyTopPlacesPath, gym.MemberTokens[0]);

        (await response.ReadJsonAsync()).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task MyTopPlaces_AsTrainer_Returns403()
    {
        var gym = await GymAsync(withVisits: false);

        using var response = await GetAsync(gym.Client, MyTopPlacesPath, gym.TrainerToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- Helpers ----

    private async Task<TopStudentsResponse> TopAsync(Gym gym, DateTimeOffset at)
    {
        await using var scope = Fixture.CreateScope();
        var handler = new GetTopStudentsHandler(scope.ServiceProvider.GetRequiredService<IAppDbContext>(), CalendarAt(at));

        var result = await handler.Handle(gym.TrainerAccountId, gym.Month.Year, gym.Month.Month, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private async Task<int> AnnounceAsync(DateTimeOffset at)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var calendar = CalendarAt(at);
        var sms = new TopStudentSms(db, calendar, Scheduler(clear: false), NullLogger<TopStudentSms>.Instance);
        var handler = new AnnounceTopStudentsHandler(db, calendar, sms);

        return await handler.Handle(TestContext.Current.CancellationToken);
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
    private async Task TurnTopStudentSmsOnAsync()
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
            topStudentEnabled: true, walletChargeEnabled: false).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A row the nightly run would have kept, written straight in for the member's card on the real today.</summary>
    private async Task<Guid> KeepAsync(Gym gym, Guid memberId, JalaliMonth month, int place, int sessions, int onTime, DateOnly announcedOn)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = MonthlyTopStudent.Create(gym.TrainerId, month, new RankedStudent(memberId, place, sessions, onTime, Absent: 0), announcedOn);
        db.MonthlyTopStudents.Add(row);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return row.Id;
    }

    /// <summary>The student's link ended on <paramref name="day"/>. Written straight in, since a link ends only on the real today through the API.</summary>
    private async Task EndLinkOnAsync(Guid memberId, DateOnly day)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE trainer_links SET ended_on = {day}, end_reason = 'ByMember' WHERE member_id = {memberId}",
            TestContext.Current.CancellationToken);
    }

    private static GymCalendar CalendarAt(DateTimeOffset at) =>
        new(new FakeTimeProvider(at), Options.Create(new GymCalendarOptions { TimeZone = "Asia/Tehran" }));

    /// <summary>
    /// The trainer, four students linked, a session every day at 13:00 from tomorrow, each student in
    /// all of them for four weeks, and (unless asked not to) their check-ins of the month read.
    /// </summary>
    private async Task<Gym> GymAsync(bool withVisits = true)
    {
        var trainer = await AddTrainerAsync();
        var client = Fixture.CreateClient();
        var trainerToken = await SignInAsync(client, TrainerPhone);
        var tomorrow = Today().AddDays(1);

        var memberIds = new List<Guid>();
        var memberTokens = new List<string>();
        foreach (var (name, phone) in Students)
        {
            var member = await AddMemberAsync(name, phone);
            var token = await SignInAsync(client, phone);
            await LinkAsync(client, trainer.Id, token, trainerToken);
            memberIds.Add(member.Id);
            memberTokens.Add(token);
        }

        var days = Enum.GetValues<DayOfWeek>();
        await PutAsync(client, trainerToken, "/api/site/timetable/pattern", new
        {
            startsOn = Iso(tomorrow),
            sessions = days.Select(day => new { day = day.ToString(), start = "13:00:00", end = "14:00:00", capacity = 10 }).ToArray(),
        });
        foreach (var memberId in memberIds)
        {
            await PutAsync(client, trainerToken, $"/api/site/coaching/students/{memberId}/schedule", new
            {
                startsOn = Iso(tomorrow),
                endsOn = Iso(tomorrow.AddDays(27)),
                slots = days.Select(day => new { day = day.ToString(), start = "13:00:00", end = "14:00:00" }).ToArray(),
            });
        }

        // The month around two weeks from now: at least 14 of the four weeks fall in it.
        var month = JalaliMonth.Of(tomorrow.AddDays(14));
        var dates = Enumerable.Range(0, 28).Select(tomorrow.AddDays).Where(date => JalaliMonth.Of(date) == month).ToList();

        if (withVisits)
        {
            // Ali on time every day; Sara late once; Mina absent twice; Reza late three times.
            await VisitsAsync(memberIds[0], dates.Select(date => At(date, 13, 0)));
            await VisitsAsync(memberIds[1], dates.Select((date, i) => At(date, 13, i == 0 ? 20 : 0)));
            await VisitsAsync(memberIds[2], dates.Skip(2).Select(date => At(date, 12, 50)));
            await VisitsAsync(memberIds[3], dates.Select((date, i) => At(date, 13, i < 3 ? 30 : 0)));
        }

        return new Gym(client, trainerToken, trainer.Id, await TrainerAccountIdAsync(), memberIds, memberTokens, month, dates);
    }

    /// <summary>Each check-in at the desk on the member's one plan, checked out an hour later.</summary>
    private async Task VisitsAsync(Guid memberId, IEnumerable<DateTimeOffset> checkIns)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var plan = Subscription.CreateMembership(memberId, 30, 10_000m, Today()).Value;
        db.Subscriptions.Add(plan);

        foreach (var checkedInAt in checkIns)
        {
            var visit = Attendance.CheckIn(memberId, plan.Id, TestLockers.IdOf(1), checkedInAt);
            visit.CheckOut(checkedInAt.AddHours(1)).IsSuccess.ShouldBeTrue();
            db.Attendances.Add(visit);
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The member asks the trainer, and the trainer accepts with the default period.</summary>
    private static async Task LinkAsync(HttpClient client, Guid trainerId, string memberToken, string trainerToken)
    {
        var ask = new HttpRequestMessage(HttpMethod.Post, "/api/site/coaching/my-trainer/request").WithBearer(memberToken);
        ask.Content = JsonContent.Create(new { trainerId });
        using var asked = await client.SendAsync(ask, TestContext.Current.CancellationToken);
        asked.StatusCode.ShouldBe(HttpStatusCode.OK);
        var requestId = (await asked.ReadJsonAsync()).GetProperty("request").GetProperty("requestId").GetGuid();

        using var accepted = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, $"/api/site/coaching/requests/{requestId}/accept").WithBearer(trainerToken),
            TestContext.Current.CancellationToken);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task PutAsync(HttpClient client, string token, string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, path).WithBearer(token);
        request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string token) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Get, path).WithBearer(token), TestContext.Current.CancellationToken);

    private async Task<string> SignInAsync(HttpClient client, string phone)
    {
        using var signIn = await client.SignInWithCodeAsync(Fixture, phone);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await signIn.ReadJsonAsync()).GetProperty("access").GetProperty("accessToken").GetString()!;
    }

    private DateOnly Today() => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    private async Task<Member> AddMemberAsync(string name, string phone)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed(name, phone);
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

    /// <summary>The site account the trainer signed in with: the handlers take the account, not the trainer.</summary>
    private async Task<Guid> TrainerAccountIdAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().SiteAccounts.AsNoTracking()
            .Where(account => account.TrainerId != null)
            .Select(account => account.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A moment on <paramref name="day"/> at the given time on Tehran's clock.</summary>
    private static DateTimeOffset At(DateOnly day, int hour, int minute)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Unspecified);

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Tehran), TimeSpan.Zero);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed record Gym(
        HttpClient Client,
        string TrainerToken,
        Guid TrainerId,
        Guid TrainerAccountId,
        IReadOnlyList<Guid> MemberIds,
        IReadOnlyList<string> MemberTokens,
        JalaliMonth Month,
        IReadOnlyList<DateOnly> Dates);
}
