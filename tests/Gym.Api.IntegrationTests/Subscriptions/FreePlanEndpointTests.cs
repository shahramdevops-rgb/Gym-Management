using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances.ListCurrentlyInside;
using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.Common.Sms;
using Gym.Application.History.ListSales;
using Gym.Application.Subscriptions;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Subscriptions;

/// <summary>
/// The free plan the Owner gives: <c>POST /api/members/{id}/subscriptions/free</c> (BUSINESS_RULES.md §4
/// <i>Free plan</i>, task 6.5.39). A site token on it is refused by <c>SchemeSeparationTests</c>,
/// which calls every endpoint the app maps.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class FreePlanEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string Reason = "بستگان درجه یک";

    private static int _phoneSuffix;

    // ---- Giving it ----

    [Fact]
    public async Task SellFree_Owner_GivesAPlanAtZeroStartingToday()
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var today = Today();

        using var response = await SellFreeAsync(client, token, member.Id, sessionCount: 12, Reason);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var plan = await ReadAsync(response);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/subscriptions/{plan.Id}");
        plan.MemberId.ShouldBe(member.Id);
        plan.IsFree.ShouldBeTrue();
        plan.FreeReason.ShouldBe(Reason);
        plan.Price.ShouldBe(0m);
        plan.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        plan.TotalSessions.ShouldBe(12);
        plan.DurationDays.ShouldBe(45);
        plan.StartDate.ShouldBe(today);
        plan.EndDate.ShouldBe(today.AddDays(44));
        plan.Status.ShouldBe(SubscriptionStatus.Active);
        plan.IsSingleSession.ShouldBeFalse();
    }

    [Fact]
    public async Task SellFree_Staff_Returns403AndSavesNothing()
    {
        // §1: only the Owner gives a free plan, though Staff sell every other plan.
        var (client, token) = await StaffClientAsync();
        var member = await AddMemberAsync();

        using var response = await SellFreeAsync(client, token, member.Id, sessionCount: 12, Reason);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SubscriptionsOfAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task SellFree_SessionPriceNotSet_StillGivesIt()
    {
        // A free plan reads no price, so it does not wait for the Owner to set one.
        var (client, token) = await OwnerClientAsync();

        using var response = await SellFreeAsync(client, token, (await AddMemberAsync()).Id, sessionCount: 10, Reason);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SellFree_NoReason_Returns400WithFieldCode(string reason)
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();

        using var response = await SellFreeAsync(client, token, member.Id, sessionCount: 12, reason);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "reason")).ShouldBe("Subscriptions.FreeReasonRequired");
        (await SubscriptionsOfAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task SellFree_ReasonTooLong_Returns400WithFieldCode()
    {
        var (client, token) = await OwnerClientAsync();

        using var response = await SellFreeAsync(
            client, token, (await AddMemberAsync()).Id, sessionCount: 12, new string('ا', Subscription.FreeReasonMaxLength + 1));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "reason")).ShouldBe("Subscriptions.FreeReasonTooLong");
    }

    [Theory]
    [InlineData(4, "Subscriptions.SessionCountTooLow")]
    [InlineData(31, "Subscriptions.SessionCountTooHigh")]
    public async Task SellFree_SessionsOutsideTheTable_Returns400WithFieldCode(int sessions, string code)
    {
        var (client, token) = await OwnerClientAsync();

        using var response = await SellFreeAsync(client, token, (await AddMemberAsync()).Id, sessions, Reason);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sessionCount")).ShouldBe(code);
    }

    [Fact]
    public async Task SellFree_UnknownMember_Returns404()
    {
        var (client, token) = await OwnerClientAsync();

        using var response = await SellFreeAsync(client, token, Guid.CreateVersion7(), sessionCount: 12, Reason);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SellFree_InactiveMember_IsRefusedLikeAnySale()
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync(active: false);

        using var response = await SellFreeAsync(client, token, member.Id, sessionCount: 12, Reason);

        (await response.ReadErrorCodeAsync()).ShouldBe("Members.Inactive");
        (await SubscriptionsOfAsync(member.Id)).ShouldBeEmpty();
    }

    // ---- An ordinary plan otherwise ----

    [Fact]
    public async Task SellFree_BehindAPaidPlan_IsQueuedAfterIt()
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var paid = await AssignOkAsync(client, token, member.Id);

        var free = await SellFreeOkAsync(client, token, member.Id, sessionCount: 12);

        free.StartDate.ShouldBe(paid.EndDate.AddDays(1));
        free.Status.ShouldBe(SubscriptionStatus.Upcoming);
    }

    [Fact]
    public async Task Renew_AfterAFreePlan_SellsTheSameSessionsPaid()
    {
        // §4 Free plan: renewing is how the member becomes an ordinary member.
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var free = await SellFreeOkAsync(client, token, member.Id, sessionCount: 12);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 75_000m);

        using var response = await SendAsync(client, token, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions/renew");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var renewed = await ReadAsync(response);
        renewed.IsFree.ShouldBeFalse();
        renewed.FreeReason.ShouldBeNull();
        renewed.TotalSessions.ShouldBe(12);
        renewed.Price.ShouldBe(900_000m);
        renewed.StartDate.ShouldBe(free.EndDate.AddDays(1));
    }

    [Fact]
    public async Task CheckIn_OnAFreePlan_UsesItsSessionAndTheBoardSaysItIsFree()
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var free = await SellFreeOkAsync(client, token, member.Id, sessionCount: 12);

        var visit = await TestLockers.CheckInOkAsync(client, token, member.Id);

        visit.SubscriptionId.ShouldBe(free.Id);
        (await SubscriptionsOfAsync(member.Id)).ShouldHaveSingleItem().UsedSessions.ShouldBe(1);

        using var inside = await SendAsync(client, token, HttpMethod.Get, "/api/attendance/currently-inside");
        inside.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = (await inside.Content.ReadFromJsonAsync<PagedResponse<CurrentlyInsideResponse>>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Items.ShouldHaveSingleItem();
        row.IsFreePlan.ShouldBeTrue();
        row.RemainingSessions.ShouldBe(11);
    }

    [Fact]
    public async Task ListSales_FreePlan_IsAPlanAtZeroMarkedFreeWithItsReason()
    {
        // §12 Sales in the history: it stays under «فروش پلن», at 0 and paid.
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var free = await SellFreeOkAsync(client, token, member.Id, sessionCount: 12);
        var paid = await AssignOkAsync(client, token, member.Id);

        using var response = await SendAsync(client, token, HttpMethod.Get, "/api/sales?source=Subscription");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rows = (await response.Content.ReadFromJsonAsync<PagedResponse<HistorySaleResponse>>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Items;
        var freeRow = rows.Single(row => row.Id == free.Id);
        freeRow.IsFreePlan.ShouldBeTrue();
        freeRow.FreeReason.ShouldBe(Reason);
        freeRow.Amount.ShouldBe(0m);
        freeRow.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        var paidRow = rows.Single(row => row.Id == paid.Id);
        paidRow.IsFreePlan.ShouldBeFalse();
        paidRow.FreeReason.ShouldBeNull();
    }

    // ---- The welcome (§10) ----

    [Fact]
    public async Task SellFree_FirstPlan_AsksForTheWelcome()
    {
        await TurnOnWelcomeAsync();
        var (client, token) = await OwnerClientAsync();
        var scheduler = WelcomeScheduler();

        var free = await SellFreeOkAsync(client, token, (await AddMemberAsync()).Id, sessionCount: 12);

        scheduler.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(free.Id);
    }

    [Fact]
    public async Task Assign_PaidPlanAfterAFreeOne_AsksForNothing()
    {
        // The free plan was the first; the first paid plan makes them a new member, not a new welcome.
        await TurnOnWelcomeAsync();
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        await SellFreeOkAsync(client, token, member.Id, sessionCount: 12);
        var scheduler = WelcomeScheduler();

        await AssignOkAsync(client, token, member.Id);

        scheduler.Asked.ShouldBeEmpty();
    }

    // ---- The database holds it too ----

    [Theory]
    [InlineData(true, 100_000, "دلیل", false)] // free at a price
    [InlineData(true, 0, null, false)] // free with no reason
    [InlineData(true, 0, "   ", false)] // free with a blank reason
    [InlineData(false, 0, "دلیل", false)] // a reason on a plan that is not free
    [InlineData(true, 0, "دلیل", true)] // a free single visit
    public async Task Insert_ShapeAFreePlanCannotHave_IsRefusedByTheCheckConstraint(
        bool isFree, int price, string? reason, bool singleSession)
    {
        var member = await AddMemberAsync();
        var today = Today();
        var (sessions, days, end) = singleSession ? (1, 1, today) : (10, 30, today.AddDays(29));

        var insert = async () =>
        {
            await using var scope = Fixture.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions, start_date, end_date,
                                           used_sessions, total_frozen_days, is_single_session, is_free, free_reason, created_at)
                VALUES ({Guid.CreateVersion7()}, {member.Id}, {(decimal)price}, {days}, {sessions}, {today}, {end},
                        0, 0, {singleSession}, {isFree}, {reason}, now())
                """,
                TestContext.Current.CancellationToken);
        };

        (await Should.ThrowAsync<Npgsql.PostgresException>(insert)).ConstraintName.ShouldBe("ck_subscriptions_free");
    }

    [Fact]
    public async Task Insert_FreePlanAtZeroWithAReason_IsAccepted()
    {
        var member = await AddMemberAsync();
        var today = Today();

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions, start_date, end_date,
                                       used_sessions, total_frozen_days, is_free, free_reason, created_at)
            VALUES ({Guid.CreateVersion7()}, {member.Id}, 0, 30, 10, {today}, {today.AddDays(29)}, 0, 0, true, {Reason}, now())
            """,
            TestContext.Current.CancellationToken);

        (await SubscriptionsOfAsync(member.Id)).ShouldHaveSingleItem().IsFree.ShouldBeTrue();
    }

    // ---- Helpers ----

    private async Task<(HttpClient Client, string Token)> OwnerClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    private async Task<(HttpClient Client, string Token)> StaffClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("staff", TestUsers.Password));
    }

    private DateOnly Today() => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    private async Task<Member> AddMemberAsync(bool active = true)
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed("حسین کریمی", $"+98913{suffix:D7}");
        if (!active)
        {
            member.Deactivate();
        }

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    private async Task<List<Subscription>> SubscriptionsOfAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions
            .AsNoTracking()
            .Where(s => s.MemberId == memberId)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A paid plan of 10 sessions for 900,000, as the desk sells it.</summary>
    private async Task<SubscriptionResponse> AssignOkAsync(HttpClient client, string token, Guid memberId)
    {
        var plan = await TestPlans.AddAsync(Fixture);

        using var response = await SendAsync(client, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", plan.Body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return await ReadAsync(response);
    }

    private static Task<HttpResponseMessage> SellFreeAsync(
        HttpClient client, string token, Guid memberId, int sessionCount, string reason) =>
        SendAsync(client, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions/free", new { sessionCount, reason });

    private static async Task<SubscriptionResponse> SellFreeOkAsync(
        HttpClient client, string token, Guid memberId, int sessionCount)
    {
        using var response = await SellFreeAsync(client, token, memberId, sessionCount, Reason);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return await ReadAsync(response);
    }

    /// <summary>The test host's welcome scheduler (GymApiFactory), emptied of what earlier tests asked for.</summary>
    private RecordingWelcomeScheduler WelcomeScheduler()
    {
        var scheduler = Fixture.Services.GetRequiredService<IWelcomeScheduler>()
            .ShouldBeOfType<RecordingWelcomeScheduler>();
        scheduler.Clear();

        return scheduler;
    }

    /// <summary>All SMS and the welcome on; every other kind off.</summary>
    private async Task TurnOnWelcomeAsync()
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
            welcomeEnabled: true,
            welcomeBackEnabled: false,
            debtReminder: SmsKindSettings.Off,
            debtReminderMinAmount: null,
            absence: SmsKindSettings.Off,
            broadcastEnabled: false, trainerRequestEnabled: false, sessionCancelledEnabled: false, coachingPeriodEnding: SmsSettings.CoachingPeriodEndingAtStart,
            coachingWelcomeEnabled: false, renewalWelcomeEnabled: false, scheduleRequestEnabled: false, topStudentEnabled: false, walletChargeEnabled: false).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<string?> FieldErrorCodeAsync(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        return body.RootElement.GetProperty("errors").GetProperty(field)[0].GetProperty("code").GetString();
    }

    private static async Task<SubscriptionResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<SubscriptionResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }
}
