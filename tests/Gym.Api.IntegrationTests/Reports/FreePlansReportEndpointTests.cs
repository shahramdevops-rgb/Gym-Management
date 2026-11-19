using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Common;
using Gym.Application.Reports.GetFreePlans;
using Gym.Application.Subscriptions;
using Gym.Domain.Members;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Reports;

/// <summary>
/// The dashboard's «پلن‌های رایگان»: <c>GET /api/reports/free-plans</c> (BUSINESS_RULES.md §12 <i>Free
/// plans</i>, task 6.5.39).
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class FreePlansReportEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static int _phoneSuffix;

    [Fact]
    public async Task FreePlans_Owner_ListsTheRangesFreePlansNewestFirst()
    {
        var (client, token) = await ClientAsync("owner", Roles.Owner);
        var today = Today();

        var older = await AddMemberAsync("علی رضایی");
        var olderPlan = await GiveOkAsync(client, token, older.Id, 10, "مربی باشگاه");
        await MoveSaleAsync(olderPlan.Id, Calendar().StartOfDayUtc(today.AddDays(-2)).AddHours(9));
        var newer = await AddMemberAsync("مریم کاظمی");
        var newerPlan = await GiveOkAsync(client, token, newer.Id, 12, "بستگان درجه یک");

        // Left out: one given before the range, one cancelled, and a paid plan.
        var beforeRange = await GiveOkAsync(client, token, (await AddMemberAsync("رضا کریمی")).Id, 10, "همکار");
        await MoveSaleAsync(beforeRange.Id, Calendar().StartOfDayUtc(today.AddDays(-10)).AddHours(9));
        var cancelled = await GiveOkAsync(client, token, (await AddMemberAsync("سارا امینی")).Id, 10, "اشتباه");
        using (var cancel = await SendAsync(client, token, HttpMethod.Post, $"/api/subscriptions/{cancelled.Id}/cancel", new { reason = "انصراف" }))
        {
            cancel.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var plan = await TestPlans.AddAsync(Fixture);
        using (var paid = await SendAsync(client, token, HttpMethod.Post, $"/api/members/{(await AddMemberAsync("حسن نوری")).Id}/subscriptions", plan.Body))
        {
            paid.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var report = await GetOkAsync(client, token, today.AddDays(-5), today);

        report.From.ShouldBe(today.AddDays(-5));
        report.To.ShouldBe(today);
        report.Plans.Select(row => row.SubscriptionId).ShouldBe([newerPlan.Id, olderPlan.Id]);
        var first = report.Plans[0];
        first.MemberId.ShouldBe(newer.Id);
        first.FullName.ShouldBe(newer.FullName);
        first.PhoneNumber.ShouldBe(newer.PhoneNumber);
        first.TotalSessions.ShouldBe(12);
        first.UsedSessions.ShouldBe(0);
        first.StartDate.ShouldBe(today);
        first.EndDate.ShouldBe(today.AddDays(44));
        first.Status.ShouldBe(SubscriptionStatus.Active);
        first.Reason.ShouldBe("بستگان درجه یک");
    }

    [Fact]
    public async Task FreePlans_NothingGiven_ReturnsAnEmptyList()
    {
        var (client, token) = await ClientAsync("owner", Roles.Owner);

        var report = await GetOkAsync(client, token, Today(), Today());

        report.Plans.ShouldBeEmpty();
    }

    [Fact]
    public async Task FreePlans_Staff_Returns403()
    {
        var (client, token) = await ClientAsync("staff", Roles.Staff);

        using var response = await SendAsync(client, token, HttpMethod.Get, $"/api/reports/free-plans?{Range(Today(), Today())}");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FreePlans_NoRange_Returns400WithItsCode()
    {
        var (client, token) = await ClientAsync("owner", Roles.Owner);

        using var response = await SendAsync(client, token, HttpMethod.Get, "/api/reports/free-plans");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Reports.DateRangeRequired");
    }

    // ---- Helpers ----

    private async Task<(HttpClient Client, string Token)> ClientAsync(string userName, string role)
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: userName, role: role);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync(userName, TestUsers.Password));
    }

    private IGymCalendar Calendar() => Fixture.Services.GetRequiredService<IGymCalendar>();

    private DateOnly Today() => Calendar().Today();

    private static string Range(DateOnly from, DateOnly to) =>
        $"from={from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&to={to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    private async Task<Member> AddMemberAsync(string fullName)
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed(fullName, $"+98917{suffix:D7}");

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    private static async Task<SubscriptionResponse> GiveOkAsync(
        HttpClient client, string token, Guid memberId, int sessionCount, string reason)
    {
        using var response = await SendAsync(
            client, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions/free", new { sessionCount, reason });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<SubscriptionResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    private async Task MoveSaleAsync(Guid subscriptionId, DateTimeOffset createdAt)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE subscriptions SET created_at = {createdAt} WHERE id = {subscriptionId}",
            TestContext.Current.CancellationToken);
    }

    private static async Task<FreePlansResponse> GetOkAsync(HttpClient client, string token, DateOnly from, DateOnly to)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, $"/api/reports/free-plans?{Range(from, to)}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<FreePlansResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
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
