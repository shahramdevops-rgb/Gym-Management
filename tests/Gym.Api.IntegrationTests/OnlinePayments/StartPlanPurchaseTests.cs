using System.Net;

using Gym.Api.Configuration;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common.Gateway;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>Starting to buy a plan: <c>POST /api/site/me/purchases</c> (BUSINESS_RULES.md §17, task 17.2).</summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class StartPlanPurchaseTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    [Fact]
    public async Task Start_AMember_OpensAPaymentAndSellsNothingYet()
    {
        var (member, client, token) = await BuyerAsync();

        using var response = await StartAsync(client, token, sessions: 12);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("amount").GetDecimal().ShouldBe(1_800_000m);
        var row = await RowAsync(body.GetProperty("id").GetGuid());
        row.MemberId.ShouldBe(member.Id);
        row.Status.ShouldBe(OnlinePaymentStatus.Open);
        row.Authority.ShouldBe(body.GetProperty("authority").GetString());
        row.SessionPrice.ShouldBe(SessionPrice);
        (await PlansAsync()).ShouldBeEmpty();
        (await PaymentsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WhileBuyingIsClosed_IsRefused()
    {
        await BuyerAsync();
        using var client = Fixture.CreateClient(new Dictionary<string, string?> { [$"{OnlinePaymentOptions.SectionName}:Enabled"] = "false" });
        var token = await SignInAsync(client);

        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.Closed");
    }

    [Fact]
    public async Task Start_WithoutSigningIn_IsRefused()
    {
        using var client = Fixture.CreateClient();

        using var response = await client.PostAsync(PurchasesPath, content: null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Start_AMemberDeactivatedSinceTheySignedIn_IsRefused()
    {
        var (member, client, token) = await BuyerAsync();
        await DeactivateAsync(member.Id);

        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.Forbidden, "Coaching.MemberInactive");
    }

    [Fact]
    public async Task Start_WithAPlanWaitingToStart_IsRefused()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using (var withOneRunning = await StartAsync(client, token))
        {
            withOneRunning.StatusCode.ShouldBe(HttpStatusCode.OK, "a plan running now does not stop buying the next one.");
        }

        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.PlanAlreadyWaiting");
    }

    [Fact]
    public async Task Start_BeforeTheOwnerSetsAPrice_IsRefused()
    {
        await AddMemberAsync();
        using var client = Fixture.CreateClient();
        var token = await SignInAsync(client);

        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "Pricing.SessionPriceNotSet");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(31)]
    public async Task Start_SessionsOutsideFiveToThirty_IsRefusedOnTheField(int sessions)
    {
        var (_, client, token) = await BuyerAsync();

        using var response = await StartAsync(client, token, sessions);

        await ShouldFailAsync(response, HttpStatusCode.BadRequest, "General.ValidationFailed");
    }

    [Fact]
    public async Task Start_WhenTheGatewayDoesNotAnswer_FailsAndLeavesNothingToPay()
    {
        await BuyerAsync();
        var gateway = new ScriptedPaymentGateway { OnStart = _ => GatewayStart.NotStarted };
        using var client = Fixture.CreateClient(
            new Dictionary<string, string?>(),
            builder => builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped<IPaymentGateway>(_ => gateway))));
        var token = await SignInAsync(client);

        using var response = await StartAsync(client, token, sessions: 12);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.GatewayUnavailable");
        var request = gateway.Started.ShouldHaveSingleItem();
        request.Amount.ShouldBe(1_800_000m);
        request.Description.ShouldBe("خرید پلن ۱۲ جلسه، باشگاه پاسارگاد");
        var row = await RowAsync(request.OrderId);
        row.Status.ShouldBe(OnlinePaymentStatus.Failed);
        row.Authority.ShouldBeNull();
    }

    [Fact]
    public async Task Start_MoreThanTheLimitFromOneAddress_IsTurnedAway()
    {
        await BuyerAsync();
        using var client = Fixture.CreateClient(new Dictionary<string, string?> { [$"{SitePurchaseRateLimitOptions.SectionName}:PermitLimit"] = "1" });
        var token = await SignInAsync(client);
        await StartOkAsync(client, token);

        using var second = await StartAsync(client, token);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
