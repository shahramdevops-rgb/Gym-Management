using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common.Gateway;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.OnlinePayments;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// What the online payment tests share: a member signed in on the site, the desk, and the test host's
/// <see cref="FakePaymentGateway"/>, which a test tells what happened at the bank.
/// </summary>
public abstract class OnlinePaymentTestBase(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    protected const string MemberPhone = "+989121234567";
    protected const string PurchasesPath = "/api/site/me/purchases";
    protected const decimal SessionPrice = 150_000m;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    private protected FakePaymentGateway Bank => Fixture.Services.GetRequiredService<FakePaymentGateway>();

    // ---- The member ----

    protected async Task<Member> AddMemberAsync(string phone = MemberPhone)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed("علی کریمی", phone);
        db.Members.Add(member);
        await db.SaveChangesAsync(Ct);

        return member;
    }

    /// <summary>Someone who signed up on the site and has never been to the gym (BUSINESS_RULES.md §16).</summary>
    protected async Task<Member> AddSiteUserAsync(string phone = MemberPhone)
    {
        var member = await AddMemberAsync(phone);
        await ExecuteAsync($"UPDATE members SET registered_at_desk = false WHERE id = '{member.Id}'");

        return member;
    }

    protected async Task<string> SignInAsync(HttpClient client, string phone = MemberPhone)
    {
        using var signIn = await client.SignInWithCodeAsync(Fixture, phone);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await signIn.ReadJsonAsync()).GetProperty("access").GetProperty("accessToken").GetString()!;
    }

    /// <summary>A member signed in on the site, with the session price set.</summary>
    protected async Task<(Member Member, HttpClient Client, string Token)> BuyerAsync(string phone = MemberPhone)
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice);
        var member = await AddMemberAsync(phone);
        var client = Fixture.CreateClient();

        return (member, client, await SignInAsync(client, phone));
    }

    protected static Task<HttpResponseMessage> StartAsync(HttpClient client, string token, int sessions = 12) =>
        client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, PurchasesPath) { Content = JsonContent.Create(new { sessionCount = sessions }) }.WithBearer(token),
            Ct);

    /// <summary>A purchase started, with the gateway's name for it, which only the database holds.</summary>
    protected async Task<(Guid Id, string Authority)> StartOkAsync(HttpClient client, string token, int sessions = 12)
    {
        using var response = await StartAsync(client, token, sessions);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var id = (await response.ReadJsonAsync()).GetProperty("id").GetGuid();

        return (id, (await RowAsync(id)).Authority.ShouldNotBeNull());
    }

    /// <summary>The browser back from the bank: always a redirect into the app.</summary>
    protected static async Task<Uri> ReturnAsync(HttpClient client, string authority, string status = "OK")
    {
        using var response = await client.GetAsync($"/api/site/payments/return?Authority={authority}&Status={status}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);

        return response.Headers.Location.ShouldNotBeNull();
    }

    protected static async Task<JsonElement> PurchaseAsync(HttpClient client, string token, Guid id)
    {
        using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, $"{PurchasesPath}/{id}").WithBearer(token), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await response.ReadJsonAsync();
    }

    /// <summary>A plan of 12 sessions bought and paid on the site; returns its member, still signed in there.</summary>
    protected async Task<(Member Member, HttpClient Client, string Token)> BuyOnlineAsync(int returns = 1, string phone = MemberPhone)
    {
        var (member, client, token) = await BuyerAsync(phone);
        var (_, authority) = await StartOkAsync(client, token, sessions: 12);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        for (var i = 0; i < returns; i++)
        {
            await ReturnAsync(client, authority);
        }

        return (member, client, token);
    }

    protected static async Task<JsonElement> PostOkAsync(HttpClient client, string token, string path, object body)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path, body);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));

        return await response.ReadJsonAsync();
    }

    protected static async Task<JsonElement> GetOkAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));

        return await response.ReadJsonAsync();
    }

    protected static async Task ShouldFailAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.StatusCode.ShouldBe(status);
        (await response.ReadJsonAsync()).GetProperty("code").GetString().ShouldBe(code);
    }

    // ---- The desk ----

    protected async Task<(HttpClient Client, string Token, Guid UserId)> DeskAsync()
    {
        var owner = await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password), owner.Id);
    }

    /// <summary>A plan the desk sold and nobody has paid: their wallet, if they have one, is left alone.</summary>
    protected static async Task<Guid> SellAtTheDeskAsync(HttpClient desk, string token, Guid memberId)
    {
        using var response = await SendAsync(
            desk, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", new { sessionCount = 10, leaveWallet = true });
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));

        return (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
    }

    /// <summary>A plan running now and so many more in the line behind it.</summary>
    protected static async Task SellWithWaitingAsync(HttpClient desk, string token, Guid memberId, int waiting)
    {
        for (var i = 0; i <= waiting; i++)
        {
            await SellAtTheDeskAsync(desk, token, memberId);
        }
    }

    protected static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, HttpMethod method, string path, object? body = null)
    {
        ArgumentNullException.ThrowIfNull(client);

        var request = new HttpRequestMessage(method, path).WithBearer(token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request, Ct);
    }

    /// <summary>Paid, and the gym said yes; the verification was sent and its answer never came (§17).</summary>
    protected Task AcceptedAndUnheardAsync(Guid onlinePaymentId) =>
        ExecuteAsync($"UPDATE online_payments SET accepted_at = started_at WHERE id = '{onlinePaymentId}'");

    protected Task DeactivateAsync(Guid memberId) =>
        ExecuteAsync($"UPDATE members SET is_active = false WHERE id = '{memberId}'");

    // ---- What was written ----

    protected async Task<OnlinePayment> RowAsync(Guid id)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OnlinePayments.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
    }

    /// <summary>The purchase a payment was written for.</summary>
    protected async Task<OnlinePayment> PurchaseOfAsync(Guid paymentId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OnlinePayments.AsNoTracking().SingleAsync(row => row.PaymentId == paymentId, Ct);
    }

    protected async Task<List<Subscription>> PlansAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions.AsNoTracking()
            .OrderBy(plan => plan.StartDate).ToListAsync(Ct);
    }

    protected async Task<List<Payment>> PaymentsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .OrderBy(payment => payment.PaidAt).ToListAsync(Ct);
    }

    protected async Task ExecuteAsync(string sql)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
    }
}
