using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances;
using Gym.Application.Common;
using Gym.Application.Lockers;
using Gym.Domain.Attendances;
using Gym.Domain.Members;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Attendances;

/// <summary>
/// <c>POST /api/members/{memberId}/attendance/check-in</c> (BUSINESS_RULES.md §7). Front desk
/// work, so both roles.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class CheckInEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static int _phoneSuffix;

    // ---- Happy path ----

    [Fact]
    public async Task CheckIn_ChosenFreeLocker_GivesThatLockerAndConsumesASession()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await TestLockers.CheckInAsync(staffClient, staffToken, member.Id, lockerNumber: 12);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attendance = await ReadAsync(response);
        attendance.MemberId.ShouldBe(member.Id);
        // The one the desk clicked, never a pick of the server's (BUSINESS_RULES.md §7, step 3).
        attendance.LockerId.ShouldBe(TestLockers.IdOf(12));
        attendance.LockerNumber.ShouldBe(12);
        attendance.UsesReservePlace.ShouldBeFalse();
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(1);
    }

    [Fact]
    public async Task CheckIn_LockerSomeoneHolds_Returns409LockerTakenAndConsumesNothing()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var plan = await AddPlanAsync();
        var holder = await AddMemberAsync();
        await AssignOkAsync(staffClient, staffToken, holder.Id, plan);
        await TestLockers.CheckInOkAsync(staffClient, staffToken, holder.Id, lockerNumber: 7);
        var member = await AddMemberAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await TestLockers.CheckInAsync(staffClient, staffToken, member.Id, lockerNumber: 7);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.LockerTaken");
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_LockerOutOfService_Returns422LockersOutOfService()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        (await SendAsync(staffClient, staffToken, HttpMethod.Post, $"/api/lockers/{TestLockers.IdOf(4)}/out-of-service")).Dispose();

        using var response = await TestLockers.CheckInAsync(staffClient, staffToken, member.Id, lockerNumber: 4);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Lockers.OutOfService");
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_UnknownLocker_Returns404LockersNotFound()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await TestLockers.CheckInWithAsync(staffClient, staffToken, member.Id, Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadErrorCodeAsync()).ShouldBe("Lockers.NotFound");
    }

    [Fact]
    public async Task CheckIn_WithoutABody_Returns400()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        // The desk always names a place now; a request that says nothing is malformed, not a
        // request for "any locker" (there is no such thing since 6.5.5).
        using var response = await SendAsync(staffClient, staffToken, HttpMethod.Post, $"/api/members/{member.Id}/attendance/check-in");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(0);
    }

    // ---- Reserve places (BUSINESS_RULES.md §6) ----

    [Fact]
    public async Task CheckIn_ReservePlaceWhileALockerIsFree_Returns422LockersStillFree()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        // One locker left, and it is free: that one comes first.
        await TestLockers.TakeOutOfServiceAllButAsync(Fixture, 72);

        using var response = await TestLockers.CheckInOnReservePlaceAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.LockersStillFree");
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_ReservePlaceWhenEveryLockerIsFull_Returns201OnAReservePlace()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var plan = await AddPlanAsync();
        // Every locker either out of service or held: the one left in service is taken.
        await TestLockers.TakeOutOfServiceAllButAsync(Fixture, 72);
        var holder = await AddMemberAsync();
        await AssignOkAsync(staffClient, staffToken, holder.Id, plan);
        await TestLockers.CheckInOkAsync(staffClient, staffToken, holder.Id, lockerNumber: 72);
        var member = await AddMemberAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await TestLockers.CheckInOnReservePlaceAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attendance = await ReadAsync(response);
        attendance.UsesReservePlace.ShouldBeTrue();
        attendance.LockerId.ShouldBeNull();
        attendance.LockerNumber.ShouldBeNull();
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(1);
    }

    [Fact]
    public async Task CheckIn_SixteenthWithoutALocker_Returns422ReserveFull()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var plan = await AddPlanAsync();
        await TestLockers.TakeOutOfServiceAllButAsync(Fixture);
        for (var i = 0; i < Attendance.ReservePlaceCount; i++)
        {
            var inside = await AddMemberAsync();
            await AssignOkAsync(staffClient, staffToken, inside.Id, plan);
            using var placed = await TestLockers.CheckInOnReservePlaceAsync(staffClient, staffToken, inside.Id);
            placed.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var member = await AddMemberAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await TestLockers.CheckInOnReservePlaceAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.ReserveFull");
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(0);
    }

    [Fact]
    public async Task CheckOut_FromAReservePlace_FreesItForTheNextPerson()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var plan = await AddPlanAsync();
        await TestLockers.TakeOutOfServiceAllButAsync(Fixture);
        // Fill every place, then let one go.
        var visits = new List<AttendanceResponse>();
        for (var i = 0; i < Attendance.ReservePlaceCount; i++)
        {
            var inside = await AddMemberAsync();
            await AssignOkAsync(staffClient, staffToken, inside.Id, plan);
            using var placed = await TestLockers.CheckInOnReservePlaceAsync(staffClient, staffToken, inside.Id);
            visits.Add(await ReadAsync(placed));
        }

        await CheckOutOkAsync(staffClient, staffToken, visits[0].Id);
        var member = await AddMemberAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await TestLockers.CheckInOnReservePlaceAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadAsync(response)).UsesReservePlace.ShouldBeTrue();
    }

    /// <summary>
    /// BUSINESS_RULES.md §7 and §5 <i>Member debt</i> (task 4.7): money owed never blocks a
    /// check-in. The visit is recorded and the front desk is handed the amount to mention.
    /// </summary>
    [Fact]
    public async Task CheckIn_MemberWhoOwesMoney_RecordsTheVisitAndReturnsTheOutstandingTotal()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var attendance = await ReadAsync(response);
        attendance.MemberDebt.ShouldBe(900_000m);
        (await StoredSubscriptionAsync(member.Id)).UsedSessions.ShouldBe(1);
    }

    [Fact]
    public async Task CheckIn_MemberWhoOwesNothing_ReturnsZeroDebt()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        await PayAsync(staffClient, staffToken, (await StoredSubscriptionAsync(member.Id)).Id, 900_000m);

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadAsync(response)).MemberDebt.ShouldBe(0m);
    }

    [Fact]
    public async Task CheckIn_AsOwner_Succeeds()
    {
        var (ownerClient, ownerToken) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(ownerClient, ownerToken, member.Id, plan);

        using var response = await CheckInAsync(ownerClient, ownerToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    // ---- Subscription preconditions ----

    [Fact]
    public async Task CheckIn_ExpiredSubscription_Returns422SubscriptionsExpired()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-40), today.AddDays(-10));

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Subscriptions.Expired");
    }

    [Fact]
    public async Task CheckIn_ExhaustedSubscription_Returns422SubscriptionsNoSessionsLeft()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-5), today.AddDays(24), usedSessions: 10);

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Subscriptions.NoSessionsLeft");
    }

    [Fact]
    public async Task CheckIn_ActiveAndQueuedSubscriptions_ConsumesFromTheActiveOne()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        var today = Today();
        // A member who renewed early: the queued one ends later, so ordering by end date would
        // pick it and refuse the member for the rest of the term they already paid for.
        await InsertSubscriptionAsync(member.Id, today.AddDays(-5), today.AddDays(24), usedSessions: 3);
        await InsertSubscriptionAsync(member.Id, today.AddDays(25), today.AddDays(54));

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var subscriptions = await StoredSubscriptionsAsync(member.Id);
        subscriptions.Single(s => s.StartDate == today.AddDays(-5)).UsedSessions.ShouldBe(4);
        // The queued one is untouched: neither used nor moved.
        var queued = subscriptions.Single(s => s.StartDate == today.AddDays(25));
        queued.UsedSessions.ShouldBe(0);
        queued.EndDate.ShouldBe(today.AddDays(54));
    }

    [Fact]
    public async Task CheckIn_ExhaustedWithAQueuedRenewal_PromotesTheQueuedOneAndLetsTheMemberIn()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-5), today.AddDays(24), usedSessions: 10);
        await InsertSubscriptionAsync(member.Id, today.AddDays(25), today.AddDays(54));

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var subscriptions = await StoredSubscriptionsAsync(member.Id);
        var exhausted = subscriptions.Single(s => s.StartDate == today.AddDays(-5));
        exhausted.EndDate.ShouldBe(today.AddDays(-1));
        exhausted.UsedSessions.ShouldBe(10);
        // The renewal moved to today and kept its 30 days, and this visit came out of it.
        var promoted = subscriptions.Single(s => s.StartDate == today);
        promoted.EndDate.ShouldBe(today.AddDays(29));
        promoted.UsedSessions.ShouldBe(1);
    }

    [Fact]
    public async Task CheckIn_ExhaustedWithAQueuedRenewalWhoseIdSortsFirst_StillPromotesIt()
    {
        // EF writes the two updates in key order. With the queued one first, it moves onto today
        // while the exhausted one still covers today: a moment of overlap the constraint must not
        // see until commit. Random v7 ids made this order happen now and then (the flaky test above).
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        await AddPlanAsync();
        var today = Today();
        await InsertSubscriptionAsync(
            member.Id, today.AddDays(-5), today.AddDays(24), usedSessions: 10,
            id: Guid.Parse("ffffffff-ffff-7fff-bfff-ffffffffffff"));
        await InsertSubscriptionAsync(
            member.Id, today.AddDays(25), today.AddDays(54),
            id: Guid.Parse("00000000-0000-7000-8000-000000000001"));

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var subscriptions = await StoredSubscriptionsAsync(member.Id);
        subscriptions.Single(s => s.StartDate == today.AddDays(-5)).EndDate.ShouldBe(today.AddDays(-1));
        subscriptions.Single(s => s.StartDate == today).UsedSessions.ShouldBe(1);
    }

    [Fact]
    public async Task CheckIn_ExhaustedWithSeveralQueuedPlans_BringsTheWholeLineForward()
    {
        // Bought one after another in the app (BUSINESS_RULES.md §17): all of them move, so no days
        // of nothing open up between two paid plans.
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        await AddPlanAsync();
        var today = Today();
        await InsertSubscriptionAsync(member.Id, today.AddDays(-5), today.AddDays(24), usedSessions: 10);
        await InsertSubscriptionAsync(member.Id, today.AddDays(25), today.AddDays(54));
        await InsertSubscriptionAsync(member.Id, today.AddDays(55), today.AddDays(84));
        await InsertSubscriptionAsync(member.Id, today.AddDays(85), today.AddDays(114));

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await StoredSubscriptionsAsync(member.Id))
            .Where(s => s.StartDate >= today)
            .OrderBy(s => s.StartDate)
            .Select(s => (s.StartDate, s.EndDate))
            .ShouldBe([
                (today, today.AddDays(29)),
                (today.AddDays(30), today.AddDays(59)),
                (today.AddDays(60), today.AddDays(89)),
            ]);
    }

    [Fact]
    public async Task CheckIn_ExhaustedOnItsFirstDayWithAQueuedRenewal_Returns422SubscriptionsNextStartsTomorrow()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        var today = Today();
        // Every session used on the day the plan was bought, then renewed the same day: the
        // exhausted one was closed to today, so the renewal starts tomorrow (BUSINESS_RULES.md
        // §4) and the member cannot come in again today.
        await InsertSubscriptionAsync(member.Id, today, today, usedSessions: 10);
        await InsertSubscriptionAsync(member.Id, today.AddDays(1), today.AddDays(30));

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        // Not "Subscriptions.NotStarted": the renewal is the row that refuses the visit, but the
        // reason the member needs is that today is over for them, not that a sale went wrong.
        (await response.ReadErrorCodeAsync()).ShouldBe("Subscriptions.NextStartsTomorrow");
        // Nothing moved: the refused visit consumed no session and left both rows where they were.
        var subscriptions = await StoredSubscriptionsAsync(member.Id);
        subscriptions.Single(s => s.StartDate == today).EndDate.ShouldBe(today);
        var queued = subscriptions.Single(s => s.StartDate == today.AddDays(1));
        queued.UsedSessions.ShouldBe(0);
        queued.EndDate.ShouldBe(today.AddDays(30));
    }

    [Fact]
    public async Task CheckIn_NoSubscriptionAtAll_Returns422AttendanceNoSubscription()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.NoSubscription");
    }

    // ---- Member and attendance preconditions ----

    [Fact]
    public async Task CheckIn_InactiveMember_Returns422MembersInactive()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync(active: false);

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Members.Inactive");
    }

    [Fact]
    public async Task CheckIn_AlreadyCheckedIn_Returns422AttendanceAlreadyCheckedIn()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        await CheckInOkAsync(staffClient, staffToken, member.Id);

        using var response = await CheckInAsync(staffClient, staffToken, member.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AlreadyCheckedIn");
    }

    [Fact]
    public async Task CheckIn_UnknownMember_Returns404()
    {
        var (staffClient, staffToken) = await StaffClientAsync();

        using var response = await CheckInAsync(staffClient, staffToken, Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadErrorCodeAsync()).ShouldBe("Members.NotFound");
    }

    [Fact]
    public async Task CheckIn_WithoutToken_Returns401()
    {
        using var client = Fixture.CreateClient();

        using var response = await client.PostAsync(
            $"/api/members/{Guid.CreateVersion7()}/attendance/check-in", null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    // ---- Locker occupancy now that check-in exists ----

    [Fact]
    public async Task CheckIn_ThenGetLocker_ShowsOccupiedTrue()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var (ownerClient, ownerToken) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        var locker = await GetLockerOkAsync(ownerClient, ownerToken, TestLockers.IdOf(1));

        await CheckInOkAsync(staffClient, staffToken, member.Id);

        var fetched = await GetLockerOkAsync(ownerClient, ownerToken, locker.Id);
        fetched.IsOccupied.ShouldBeTrue();
    }

    [Fact]
    public async Task CheckIn_ThenGetLocker_NamesTheMemberHoldingIt()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var (ownerClient, ownerToken) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        var locker = await GetLockerOkAsync(ownerClient, ownerToken, TestLockers.IdOf(1));

        await CheckInOkAsync(staffClient, staffToken, member.Id);

        // The desk asks "whose is locker 1?" without opening attendance (BUSINESS_RULES.md §6).
        var fetched = await GetLockerOkAsync(staffClient, staffToken, locker.Id);
        fetched.OccupiedByMemberId.ShouldBe(member.Id);
        fetched.OccupiedByMemberFullName.ShouldBe(member.FullName);
    }

    [Fact]
    public async Task CheckOut_ThenGetLocker_LeavesNoHolder()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var (ownerClient, ownerToken) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        var locker = await GetLockerOkAsync(ownerClient, ownerToken, TestLockers.IdOf(1));
        var attendance = await CheckInOkAsync(staffClient, staffToken, member.Id);

        await CheckOutOkAsync(staffClient, staffToken, attendance.Id);

        var fetched = await GetLockerOkAsync(staffClient, staffToken, locker.Id);
        fetched.OccupiedByMemberId.ShouldBeNull();
        fetched.OccupiedByMemberFullName.ShouldBeNull();
        fetched.IsOccupied.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckIn_ThenSetLockerOutOfService_Returns422LockersOccupied()
    {
        var (staffClient, staffToken) = await StaffClientAsync();
        var (ownerClient, ownerToken) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var plan = await AddPlanAsync();
        await AssignOkAsync(staffClient, staffToken, member.Id, plan);
        var locker = await GetLockerOkAsync(ownerClient, ownerToken, TestLockers.IdOf(1));
        await CheckInOkAsync(staffClient, staffToken, member.Id);

        using var response = await SendAsync(ownerClient, ownerToken, HttpMethod.Post, $"/api/lockers/{locker.Id}/out-of-service");

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Lockers.Occupied");
    }

    // ---- Helpers ----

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

    private DateOnly Today()
    {
        using var scope = Fixture.CreateScope();

        return scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today();
    }

    private async Task<Member> AddMemberAsync(bool active = true)
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed("رضا احمدی", $"+98912{suffix:D7}");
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

    private Task<TestPlan> AddPlanAsync() => TestPlans.AddAsync(Fixture);

    /// <summary>A row written directly, so states that take real days to reach can be set up in one step.</summary>
    private async Task InsertSubscriptionAsync(
        Guid memberId, DateOnly start, DateOnly end, int usedSessions = 0, Guid? id = null)
    {
        id ??= Guid.CreateVersion7();
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions,
                                       start_date, end_date, used_sessions, total_frozen_days, created_at)
            VALUES ({id}, {memberId}, 900000, 30, 10,
                    {start}, {end}, {usedSessions}, 0, now())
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

    private async Task<Subscription> StoredSubscriptionAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions
            .AsNoTracking()
            .SingleAsync(s => s.MemberId == memberId, TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> AssignAsync(HttpClient client, string token, Guid memberId, TestPlan plan) =>
        SendAsync(client, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", plan.Body);

    private static async Task AssignOkAsync(HttpClient client, string token, Guid memberId, TestPlan plan)
    {
        using var response = await AssignAsync(client, token, memberId, plan);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static async Task PayAsync(HttpClient client, string token, Guid subscriptionId, decimal amount)
    {
        using var response = await SendAsync(
            client, token, HttpMethod.Post, $"/api/subscriptions/{subscriptionId}/payments", new { amount, method = "Cash" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static async Task<LockerResponse> GetLockerOkAsync(HttpClient client, string token, Guid id)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, $"/api/lockers/{id}");
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<LockerResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    private static Task<HttpResponseMessage> CheckInAsync(HttpClient client, string token, Guid memberId) =>
        TestLockers.CheckInAsync(client, token, memberId);

    private static async Task<AttendanceResponse> CheckInOkAsync(HttpClient client, string token, Guid memberId)
    {
        using var response = await CheckInAsync(client, token, memberId);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return await ReadAsync(response);
    }

    private static async Task CheckOutOkAsync(HttpClient client, string token, Guid attendanceId)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, $"/api/attendance/{attendanceId}/check-out");
        response.EnsureSuccessStatusCode();
    }

    private static async Task<AttendanceResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AttendanceResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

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
