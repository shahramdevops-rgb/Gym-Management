using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances;
using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.Lockers;
using Gym.Domain.Members;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Attendances;

/// <summary>
/// <c>POST /api/members/{memberId}/attendance/check-in</c> with a <c>sale</c>: the desk sells a
/// single visit or a plan in the check-in box and the member goes in with the locker it clicked, in
/// one transaction (BUSINESS_RULES.md §7 <i>Confirming at the front desk</i>, roadmap 6.5.7).
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class CheckInWithSaleEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const decimal SessionPrice = 75_000m;
    private const decimal SingleVisitPrice = 150_000m;
    private const string FreeReason = "بستگان درجه یک";

    private static int _phoneSuffix;

    // ---- A plan ----

    [Fact]
    public async Task CheckIn_PlanSaleForAMemberWithNoSubscription_SellsItFromTodayAndChecksInWithThatLocker()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 12, PlanSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attendance = await ReadAsync(response);
        attendance.LockerId.ShouldBe(TestLockers.IdOf(12));
        var sold = (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
        attendance.SubscriptionId.ShouldBe(sold.Id);
        sold.IsSingleSession.ShouldBeFalse();
        sold.StartDate.ShouldBe(Today());
        sold.EndDate.ShouldBe(Today().AddDays(44)); // 12 sessions give 45 days (§3)
        sold.DurationDays.ShouldBe(45);
        sold.TotalSessions.ShouldBe(12);
        sold.UsedSessions.ShouldBe(1);
        sold.Price.ShouldBe(12 * SessionPrice);
    }

    [Fact]
    public async Task CheckIn_PlanSaleAfterAnExpiredMembership_StartsTodayAndChecksIn()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-40), today.AddDays(-10));

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 3, PlanSale(sessions: 8));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var sold = (await StoredSubscriptionsAsync(member.Id)).Single(s => s.StartDate == today);
        sold.UsedSessions.ShouldBe(1);
        (await ReadAsync(response)).SubscriptionId.ShouldBe(sold.Id);
    }

    [Fact]
    public async Task CheckIn_PlanSaleButTheLockerIsTaken_Returns409AndSellsNothing()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var holder = await AddMemberAsync();
        using (var first = await CheckInAsync(client, token, holder.Id, lockerNumber: 7, SingleVisitSale()))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 7, PlanSale(sessions: 12));

        // A subscription sold at the locker always comes with that locker: no locker, no sale.
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.LockerTaken");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckIn_PlanSaleQueuedBehindAFrozenMembership_Returns422AndSellsNothing()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-5), today.AddDays(24), frozenSince: today.AddDays(-1));

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 12));

        // The new plan would start after the frozen one ends, so the member still cannot come in
        // today, and the sale goes back with the refused check-in.
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CheckIn_PlanSaleWhenTheMembershipRanOutOnItsFirstDay_Returns422NextStartsTomorrowAndSellsNothing()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today, today.AddDays(29), usedSessions: 10);

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Subscriptions.NextStartsTomorrow");
        (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CheckIn_PlanSaleWhileTheSessionPriceIsNotSet_Returns422SessionPriceNotSet()
    {
        var (client, token) = await StaffClientAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Pricing.SessionPriceNotSet");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckIn_PlanSaleWithTooFewSessions_Returns400OnTheSessionCountField()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 4));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sessionCount")).ShouldBe("Subscriptions.SessionCountTooLow");
    }

    [Fact]
    public async Task CheckIn_PlanSaleWithMoreThan30Sessions_Returns400OnTheSessionCountField()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 31));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sessionCount")).ShouldBe("Subscriptions.SessionCountTooHigh");
    }

    [Fact]
    public async Task CheckIn_PlanSaleWithNoSessions_Returns400OnTheSessionCountField()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(
            client, token, member.Id, lockerNumber: 1, new { kind = "Membership" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sessionCount")).ShouldBe("Subscriptions.SessionCountTooLow");
    }

    [Fact]
    public async Task CheckIn_PlanSaleForAnInactiveMember_Returns422MembersInactive()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync(active: false);

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Members.Inactive");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CancelCheckIn_AfterAPlanSale_KeepsThePlanWithItsSessionBack()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();
        using var checkIn = await CheckInAsync(client, token, member.Id, lockerNumber: 1, PlanSale(sessions: 12));
        var attendance = await ReadAsync(checkIn);

        using var response = await SendAsync(client, token, HttpMethod.Post, $"/api/attendance/{attendance.Id}/cancel", CancelCheckInBody.KeepPurchases);

        // The only way a plan sold at the locker ends up without a visit: the visit is undone, the
        // plan stays for next time.
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var plan = (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
        plan.CancelledAt.ShouldBeNull();
        plan.UsedSessions.ShouldBe(0);
    }

    // ---- A single visit ----

    [Fact]
    public async Task CheckIn_SingleVisitSale_SellsOneVisitForTodayAndChecksInWithThatLocker()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 5, SingleVisitSale());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attendance = await ReadAsync(response);
        attendance.LockerId.ShouldBe(TestLockers.IdOf(5));
        var visit = (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
        attendance.SubscriptionId.ShouldBe(visit.Id);
        visit.IsSingleSession.ShouldBeTrue();
        visit.StartDate.ShouldBe(Today());
        visit.UsedSessions.ShouldBe(1);
        visit.Price.ShouldBe(SingleVisitPrice);
    }

    [Fact]
    public async Task CheckIn_SingleVisitSaleButTheLockerIsTaken_Returns409AndSellsNothing()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var holder = await AddMemberAsync();
        using (var first = await CheckInAsync(client, token, holder.Id, lockerNumber: 9, SingleVisitSale()))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 9, SingleVisitSale());

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckIn_SingleVisitSaleWithNumbers_Returns400SaleInvalid()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(
            client, token, member.Id, lockerNumber: 1, new { kind = "SingleVisit", sessionCount = 12 });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sale")).ShouldBe("Attendance.SaleInvalid");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckIn_SingleVisitSaleWhileTheMemberIsInside_Returns422AlreadyCheckedInAndSellsNothing()
    {
        var (client, token) = await StaffClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();
        using (var first = await CheckInAsync(client, token, member.Id, lockerNumber: 2, SingleVisitSale()))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 4, SingleVisitSale());

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AlreadyCheckedIn");
        (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
    }

    // ---- A free plan (§4 Free plan, roadmap 6.5.39) ----

    [Fact]
    public async Task CheckIn_FreePlanByTheOwnerForAMemberWithNoSubscription_GivesItFromTodayAndChecksInWithThatLocker()
    {
        var (client, token) = await OwnerClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 12, FreeSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attendance = await ReadAsync(response);
        attendance.LockerId.ShouldBe(TestLockers.IdOf(12));
        var given = (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem();
        attendance.SubscriptionId.ShouldBe(given.Id);
        given.IsFree.ShouldBeTrue();
        given.FreeReason.ShouldBe(FreeReason);
        given.Price.ShouldBe(0m);
        given.StartDate.ShouldBe(Today());
        given.DurationDays.ShouldBe(45); // 12 sessions give 45 days (§3)
        given.TotalSessions.ShouldBe(12);
        given.UsedSessions.ShouldBe(1);
    }

    [Fact]
    public async Task ListLockers_HolderOnAFreePlan_IsMarkedOnTheMap()
    {
        // §6: the door of a member who came in on a free plan carries «رایگان»; a paid plan's does not.
        var (client, token) = await OwnerClientAsync();
        await SetPricesAsync();
        var onFreePlan = await AddMemberAsync();
        var onPaidPlan = await AddMemberAsync();
        (await CheckInAsync(client, token, onFreePlan.Id, lockerNumber: 12, FreeSale(sessions: 12)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CheckInAsync(client, token, onPaidPlan.Id, lockerNumber: 13, PlanSale(sessions: 12)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await SendAsync(client, token, HttpMethod.Get, $"/api/lockers?pageSize={PagingRules.MaxPageSize}");

        var lockers = (await response.Content.ReadFromJsonAsync<PagedResponse<LockerResponse>>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
        lockers.Items.Single(locker => locker.Number == 12).OccupiedOnFreePlan.ShouldBeTrue();
        lockers.Items.Single(locker => locker.Number == 13).OccupiedOnFreePlan.ShouldBeFalse();
        lockers.Items.Single(locker => locker.Number == 14).OccupiedOnFreePlan.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckIn_FreePlanByStaff_Returns403AndGivesNothing()
    {
        // §4 Free plan: only the Owner gives one, though check-in itself is both roles' work.
        var (client, token) = await StaffClientAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 12, FreeSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.ReadErrorCodeAsync()).ShouldBe("Subscriptions.FreeOwnerOnly");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
        (await StoredAttendanceCountAsync(member.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_FreePlanWhileTheSessionPriceIsNotSet_StillGivesIt()
    {
        // A free plan reads no price (§4 Free plan), so the locker box gives it before any price is set.
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 2, FreeSale(sessions: 8));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem().IsFree.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task CheckIn_FreePlanWithNoReason_Returns400ReasonRequired(string? reason)
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(
            client, token, member.Id, lockerNumber: 2, new { kind = "FreeMembership", sessionCount = 12, reason });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "reason")).ShouldBe("Subscriptions.FreeReasonRequired");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckIn_FreePlanReasonTooLong_Returns400ReasonTooLong()
    {
        var (client, token) = await OwnerClientAsync();

        using var response = await CheckInAsync(
            client, token, (await AddMemberAsync()).Id, lockerNumber: 2,
            new { kind = "FreeMembership", sessionCount = 12, reason = new string('ا', Subscription.FreeReasonMaxLength + 1) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "reason")).ShouldBe("Subscriptions.FreeReasonTooLong");
    }

    [Fact]
    public async Task CheckIn_FreePlanWithNoSessions_Returns400SessionCountTooLow()
    {
        var (client, token) = await OwnerClientAsync();

        using var response = await CheckInAsync(
            client, token, (await AddMemberAsync()).Id, lockerNumber: 2, new { kind = "FreeMembership", reason = FreeReason });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sessionCount")).ShouldBe("Subscriptions.SessionCountTooLow");
    }

    [Fact]
    public async Task CheckIn_ReasonSentWithAPaidPlan_Returns400SaleInvalid()
    {
        // A reason belongs to a free plan: sent with a paid one, the caller has mixed the two up.
        var (client, token) = await OwnerClientAsync();
        await SetPricesAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(
            client, token, member.Id, lockerNumber: 2, new { kind = "Membership", sessionCount = 12, reason = FreeReason });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorCodeAsync(response, "sale")).ShouldBe("Attendance.SaleInvalid");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckIn_FreePlanQueuedBehindAFrozenMembership_Returns422AndGivesNothing()
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-5), today.AddDays(24), frozenSince: today.AddDays(-1));

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 1, FreeSale(sessions: 12));

        // As for a paid plan: it would start after the frozen one, so the member still cannot come
        // in today, and the free plan goes back with the refused check-in.
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await StoredSubscriptionsAsync(member.Id)).ShouldHaveSingleItem().IsFree.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckIn_FreePlanButTheLockerIsTaken_Returns409AndGivesNothing()
    {
        var (client, token) = await OwnerClientAsync();
        var holder = await AddMemberAsync();
        using (var first = await CheckInAsync(client, token, holder.Id, lockerNumber: 7, FreeSale(sessions: 8)))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var member = await AddMemberAsync();

        using var response = await CheckInAsync(client, token, member.Id, lockerNumber: 7, FreeSale(sessions: 12));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.LockerTaken");
        (await StoredSubscriptionsAsync(member.Id)).ShouldBeEmpty();
    }

    // ---- Helpers ----

    private static object PlanSale(int sessions) =>
        new { kind = "Membership", sessionCount = sessions };

    private static object FreeSale(int sessions) =>
        new { kind = "FreeMembership", sessionCount = sessions, reason = FreeReason };

    private static object SingleVisitSale() => new { kind = "SingleVisit" };

    private Task SetPricesAsync() =>
        TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice, singleVisitPrice: SingleVisitPrice);

    private async Task<(HttpClient Client, string Token)> StaffClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("staff", TestUsers.Password));
    }

    private async Task<(HttpClient Client, string Token)> OwnerClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    private async Task<int> StoredAttendanceCountAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attendances
            .CountAsync(a => a.MemberId == memberId, TestContext.Current.CancellationToken);
    }

    private DateOnly Today()
    {
        using var scope = Fixture.CreateScope();

        return scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today();
    }

    private async Task<Member> AddMemberAsync(bool active = true)
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed("رضا احمدی", $"+98913{suffix:D7}");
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

    /// <summary>A row written directly, so states that take real days to reach can be set up in one step.</summary>
    private async Task InsertSubscriptionAsync(
        Guid memberId, DateOnly start, DateOnly end, DateOnly? frozenSince = null, int usedSessions = 0)
    {
        var id = Guid.CreateVersion7();
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions,
                                       start_date, end_date, used_sessions, frozen_since, total_frozen_days, created_at)
            VALUES ({id}, {memberId}, 900000, 30, 10,
                    {start}, {end}, {usedSessions}, {frozenSince}, 0, now())
            """,
            TestContext.Current.CancellationToken);
    }

    private async Task<List<Subscription>> StoredSubscriptionsAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions
            .AsNoTracking()
            .Where(s => s.MemberId == memberId)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> CheckInAsync(
        HttpClient client, string token, Guid memberId, int lockerNumber, object sale) =>
        SendAsync(
            client, token, HttpMethod.Post, $"/api/members/{memberId}/attendance/check-in",
            new { lockerId = TestLockers.IdOf(lockerNumber), sale });

    private static async Task<AttendanceResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AttendanceResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static async Task<string?> FieldErrorCodeAsync(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        return body.RootElement.GetProperty("errors").GetProperty(field)[0].GetProperty("code").GetString();
    }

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
