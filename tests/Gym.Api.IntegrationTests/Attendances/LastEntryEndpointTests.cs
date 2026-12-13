using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances.LastEntry;
using Gym.Application.Common;
using Gym.Domain.Attendances;
using Gym.Domain.Audit;
using Gym.Domain.Members;
using Gym.Infrastructure.Calendar;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

namespace Gym.Api.IntegrationTests.Attendances;

/// <summary>
/// The last entry of each day: <c>GET</c> and <c>PUT /api/last-entry</c>, and every way in refused
/// after it (BUSINESS_RULES.md §7 <i>Last entry</i>, roadmap 6.5.40).
/// </summary>
/// <remarks>
/// The refusals run on a host whose <see cref="IGymCalendar"/> is pinned to a chosen time today in
/// Tehran, the way the booking tests pin theirs: the rule reads the gym's wall clock from the
/// calendar, and the real clock would make "after 21:00" true only some of the day.
/// </remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class LastEntryEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string Path = "/api/last-entry";

    private static readonly TimeOnly NinePm = new(21, 0);

    private static int _phoneSuffix;

    // ---- The seeded row ----

    [Fact]
    public void Migration_SeedsOneScheduleWithNoDaySet()
    {
        var row = Fixture.LastEntrySchedulesAfterMigration.ShouldHaveSingleItem();

        row.Id.ShouldBe(LastEntrySchedule.TheId);
        row.SetDays.ShouldBe(0);
    }

    [Fact]
    public async Task Database_SecondSchedule_IsRefused()
    {
        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync($"INSERT INTO last_entry_schedules (id, created_at) VALUES ('{Guid.CreateVersion7()}', now())"));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_last_entry_schedules_single_row");
    }

    [Theory]
    [InlineData("11:55")]
    [InlineData("23:00")]
    [InlineData("21:03")]
    [InlineData("21:00:30")]
    public async Task Database_TimeOffTheRule_IsRefused(string time)
    {
        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync($"UPDATE last_entry_schedules SET thursday = '{time}'"));

        exception.ConstraintName.ShouldBe("ck_last_entry_schedules_times");
    }

    [Theory]
    [InlineData("12:00")]
    [InlineData("22:55")]
    public async Task Database_TimeAtEitherEnd_IsAccepted(string time) =>
        await ExecuteAsync($"UPDATE last_entry_schedules SET thursday = '{time}'");

    // ---- Get ----

    [Fact]
    public async Task Get_AsStaff_BeforeTheOwnerSetsAnything_ReturnsEveryDayEmpty()
    {
        var (client, token) = await StaffClientAsync(Fixture.CreateClient());

        var times = await GetOkAsync(client, token);

        new[] { times.Saturday, times.Sunday, times.Monday, times.Tuesday, times.Wednesday, times.Thursday, times.Friday }
            .ShouldAllBe(time => time == null);
    }

    [Fact]
    public async Task Get_WithoutToken_Returns401()
    {
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync(Path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    // ---- Update ----

    [Fact]
    public async Task Update_AsOwner_SetsTheDaysTurnedOnAndLeavesTheRestEmpty()
    {
        var (client, token, _) = await OwnerClientAsync();
        var before = await GetOkAsync(client, token);

        using var response = await UpdateAsync(client, token, new { saturday = "21:00:00", friday = "18:30:00", version = before.Version });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await ReadAsync(response);
        updated.Saturday.ShouldBe(NinePm);
        updated.Friday.ShouldBe(new TimeOnly(18, 30));
        updated.Sunday.ShouldBeNull();
        updated.Version.ShouldNotBe(before.Version);

        var reread = await GetOkAsync(client, token);
        reread.Saturday.ShouldBe(NinePm);
        reread.Friday.ShouldBe(new TimeOnly(18, 30));
    }

    [Fact]
    public async Task Update_DayTurnedOff_ClearsItAndTheAuditLogKeepsTheOldTime()
    {
        var (client, token, ownerId) = await OwnerClientAsync();
        var first = await ReadAsync(await UpdateAsync(
            client, token, new { saturday = "21:00:00", version = (await GetOkAsync(client, token)).Version }));

        (await UpdateAsync(client, token, new { saturday = (string?)null, version = first.Version }))
            .EnsureSuccessStatusCode().Dispose();

        (await GetOkAsync(client, token)).Saturday.ShouldBeNull();
        await using var scope = Fixture.CreateScope();
        var update = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == nameof(LastEntrySchedule) && log.Action == AuditAction.Update)
            .OrderByDescending(log => log.OccurredAt)
            .FirstAsync(TestContext.Current.CancellationToken);
        update.UserId.ShouldBe(ownerId);
        Value(update.OldValues, nameof(LastEntrySchedule.Saturday)).GetString().ShouldStartWith("21:00");
        Value(update.NewValues, nameof(LastEntrySchedule.Saturday)).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Update_AsStaff_Returns403AndChangesNothing()
    {
        var (client, token) = await StaffClientAsync(Fixture.CreateClient());
        var before = await GetOkAsync(client, token);

        using var response = await UpdateAsync(client, token, new { saturday = "21:00:00", version = before.Version });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetOkAsync(client, token)).Saturday.ShouldBeNull();
    }

    [Theory]
    [InlineData("11:55:00", "LastEntry.TimeOutOfRange")]
    [InlineData("23:00:00", "LastEntry.TimeOutOfRange")]
    [InlineData("21:03:00", "LastEntry.TimeNotOnStep")]
    public async Task Update_TimeOffTheRule_Returns400WithTheDaysFieldCode(string time, string code)
    {
        var (client, token, _) = await OwnerClientAsync();
        var before = await GetOkAsync(client, token);

        using var response = await UpdateAsync(client, token, new { monday = time, version = before.Version });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("errors").GetProperty("monday")[0].GetProperty("code").GetString().ShouldBe(code);
        (await GetOkAsync(client, token)).Monday.ShouldBeNull();
    }

    [Fact]
    public async Task Update_StaleVersion_Returns409ChangedConcurrently()
    {
        var (client, token, _) = await OwnerClientAsync();
        var before = await GetOkAsync(client, token);
        (await UpdateAsync(client, token, new { saturday = "21:00:00", version = before.Version })).EnsureSuccessStatusCode().Dispose();

        using var response = await UpdateAsync(client, token, new { saturday = "20:00:00", version = before.Version });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadErrorCodeAsync()).ShouldBe("LastEntry.ChangedConcurrently");
        (await GetOkAsync(client, token)).Saturday.ShouldBe(NinePm);
    }

    // ---- Every way in, after the last entry ----

    [Fact]
    public async Task CheckIn_AfterTodaysLastEntry_Returns422AfterLastEntry()
    {
        await SetEveryDayAsync(NinePm);
        await using var host = HostAt(new TimeOnly(21, 1));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberWithPlanAsync();

        using var response = await TestLockers.CheckInAsync(client, token, member.Id, lockerNumber: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AfterLastEntry");
        (await VisitCountAsync()).ShouldBe(0);
        (await UsedSessionsAsync(member.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_WithASaleAfterTodaysLastEntry_Returns422AndSellsNothing()
    {
        await SetEveryDayAsync(NinePm);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 100_000m, singleVisitPrice: 150_000m);
        await using var host = HostAt(new TimeOnly(22, 0));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberAsync();

        using var response = await SendAsync(
            client, token, HttpMethod.Post, $"/api/members/{member.Id}/attendance/check-in",
            new { lockerId = TestLockers.IdOf(1), sale = new { kind = "SingleVisit" } });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AfterLastEntry");
        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions
            .CountAsync(s => s.MemberId == member.Id, TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_OnAReservePlaceAfterTodaysLastEntry_Returns422AfterLastEntry()
    {
        await SetEveryDayAsync(NinePm);
        await TestLockers.TakeOutOfServiceAllButAsync(Fixture);
        await using var host = HostAt(new TimeOnly(21, 30));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberWithPlanAsync();

        using var response = await TestLockers.CheckInOnReservePlaceAsync(client, token, member.Id);

        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AfterLastEntry");
    }

    [Fact]
    public async Task CardioOnlyCheckIn_AfterTodaysLastEntry_Returns422AfterLastEntry()
    {
        await SetEveryDayAsync(NinePm);
        await using var host = HostAt(new TimeOnly(21, 1));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberAsync();

        using var response = await SendAsync(
            client, token, HttpMethod.Post, $"/api/members/{member.Id}/attendance/cardio-only-check-in",
            new { lockerId = TestLockers.IdOf(1) });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AfterLastEntry");
        (await VisitCountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task GuestCheckIn_AfterTodaysLastEntry_Returns422AfterLastEntry()
    {
        await SetEveryDayAsync(NinePm);
        await using var host = HostAt(new TimeOnly(21, 1));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));

        using var response = await TestGuests.CheckInAsync(client, token, "مریم احمدی", lockerNumber: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AfterLastEntry");
        (await VisitCountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task CheckIn_AsOwnerAfterTodaysLastEntry_IsRefusedToo()
    {
        await SetEveryDayAsync(NinePm);
        await using var host = HostAt(new TimeOnly(21, 1));
        var (client, token, _) = await OwnerClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberWithPlanAsync();

        using var response = await TestLockers.CheckInAsync(client, token, member.Id, lockerNumber: 1);

        (await response.ReadErrorCodeAsync()).ShouldBe("Attendance.AfterLastEntry");
    }

    // ---- Still open ----

    [Fact]
    public async Task CheckIn_DuringTheLastEntryMinute_Returns201()
    {
        await SetEveryDayAsync(NinePm);
        await using var host = HostAt(new TimeOnly(21, 0, 59));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberWithPlanAsync();

        using var response = await TestLockers.CheckInAsync(client, token, member.Id, lockerNumber: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CheckIn_TodayTurnedOff_Returns201AtAnyHour()
    {
        // Every other day ends at 12:00; today has no limit, so 23:30 is still open.
        var today = RealToday().DayOfWeek;
        await SetEveryDayAsync(new TimeOnly(12, 0));
        await ExecuteAsync($"UPDATE last_entry_schedules SET {today.ToString().ToLowerInvariant()} = NULL");
        await using var host = HostAt(new TimeOnly(23, 30));
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberWithPlanAsync();

        using var response = await TestLockers.CheckInAsync(client, token, member.Id, lockerNumber: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CheckOutAndCafeAndCharges_AfterTodaysLastEntry_StillWork()
    {
        // A member came in at 20:55; at 21:30 the desk records their هوازی, and they check out.
        await SetEveryDayAsync(NinePm);
        var clock = ClockAt(new TimeOnly(20, 55));
        await using var host = HostOn(clock);
        var (client, token) = await StaffClientAsync(DatabaseFixture.CreateClient(host));
        var member = await AddMemberWithPlanAsync();
        var visit = await TestLockers.CheckInOkAsync(client, token, member.Id, lockerNumber: 1);

        clock.Advance(TimeSpan.FromMinutes(35));

        using (var cardio = await SendAsync(
            client, token, HttpMethod.Post, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Cardio", amount = 50_000m }))
        {
            cardio.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        using var checkOut = await SendAsync(client, token, HttpMethod.Post, $"/api/attendance/{visit.Id}/check-out");
        checkOut.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // ---- Helpers ----

    /// <summary>A host whose gym calendar reads <paramref name="tehranTime"/> today, and stays there.</summary>
    private WebApplicationFactory<Program> HostAt(TimeOnly tehranTime) => HostOn(ClockAt(tehranTime));

    private WebApplicationFactory<Program> HostOn(FakeTimeProvider clock)
    {
        var calendar = new GymCalendar(clock, Options.Create(new GymCalendarOptions { TimeZone = "Asia/Tehran" }));

        return Fixture.CreateHost(services => services.AddSingleton<IGymCalendar>(calendar));
    }

    /// <summary>A clock at <paramref name="tehranTime"/> on today's date in Tehran.</summary>
    private FakeTimeProvider ClockAt(TimeOnly tehranTime)
    {
        using var scope = Fixture.CreateScope();
        var real = scope.ServiceProvider.GetRequiredService<IGymCalendar>();

        return new FakeTimeProvider(real.StartOfDayUtc(real.Today()).Add(tehranTime.ToTimeSpan()));
    }

    private DateOnly RealToday()
    {
        using var scope = Fixture.CreateScope();

        return scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today();
    }

    private Task SetEveryDayAsync(TimeOnly time) =>
        ExecuteAsync(
            $"""
            UPDATE last_entry_schedules SET saturday = '{time:HH\:mm}', sunday = '{time:HH\:mm}', monday = '{time:HH\:mm}',
                tuesday = '{time:HH\:mm}', wednesday = '{time:HH\:mm}', thursday = '{time:HH\:mm}', friday = '{time:HH\:mm}'
            """);

    private async Task<(HttpClient Client, string Token)> StaffClientAsync(HttpClient client)
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);

        return (client, await client.LoginForAccessTokenAsync("staff", TestUsers.Password));
    }

    private Task<(HttpClient Client, string Token, Guid UserId)> OwnerClientAsync() => OwnerClientAsync(Fixture.CreateClient());

    private async Task<(HttpClient Client, string Token, Guid UserId)> OwnerClientAsync(HttpClient client)
    {
        var owner = await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password), owner.Id);
    }

    private async Task<Member> AddMemberAsync()
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed("سارا کریمی", $"+98916{suffix:D7}");
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    /// <summary>A member with a 10-session plan active today, written directly.</summary>
    private async Task<Member> AddMemberWithPlanAsync()
    {
        var member = await AddMemberAsync();
        var today = RealToday();
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions,
                                       start_date, end_date, used_sessions, total_frozen_days, created_at)
            VALUES ({Guid.CreateVersion7()}, {member.Id}, 900000, 30, 10,
                    {today.AddDays(-5)}, {today.AddDays(24)}, 0, 0, now())
            """,
            TestContext.Current.CancellationToken);

        return member;
    }

    private async Task<int> VisitCountAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attendances
            .CountAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> UsedSessionsAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions
            .Where(s => s.MemberId == memberId)
            .SumAsync(s => s.UsedSessions, TestContext.Current.CancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);

        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static JsonElement Value(string? json, string field)
    {
        using var document = JsonDocument.Parse(json.ShouldNotBeNull());

        return document.RootElement.GetProperty(field).Clone();
    }

    private static async Task<LastEntryResponse> GetOkAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, Path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await ReadAsync(response);
    }

    private static Task<HttpResponseMessage> UpdateAsync(HttpClient client, string token, object body) =>
        SendAsync(client, token, HttpMethod.Put, Path, body);

    private static async Task<LastEntryResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<LastEntryResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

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
