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
        body.GetProperty("payUrl").GetString().ShouldBe($"/api/site/fake-bank/{row.Authority}");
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
    public async Task Start_ASiteUser_IsSentToTheDeskForTheirFirstPlan()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice);
        await AddSiteUserAsync();
        using var client = Fixture.CreateClient();
        var token = await SignInAsync(client);

        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.MembersOnly");
    }

    [Fact]
    public async Task Start_ASiteUserTheDeskSoldAPlanTo_IsAMemberLikeAnyOther()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice);
        var member = await AddSiteUserAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var client = Fixture.CreateClient();

        await StartOkAsync(client, await SignInAsync(client));
    }

    [Fact]
    public async Task Start_WhileAnEarlierPaymentIsBeingVerified_IsRefused()
    {
        // Paid and accepted, and the bank's answer to the verification was not heard: buying again now
        // could end in two plans (decided by the developer, 1405/10/03).
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        await AcceptedAndUnheardAsync(id);
        (await PurchaseAsync(client, token, id)).GetProperty("isBeingVerified").GetBoolean().ShouldBeTrue();

        using (var refused = await StartAsync(client, token))
        {
            await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierPaymentUnsettled");
        }

        // The bank says it never took the money: nothing stands in the way any more.
        Bank.Tell(authority, GatewayPaymentState.Failed);
        await ReturnAsync(client, authority);
        await StartOkAsync(client, token);
    }

    [Fact]
    public async Task Start_WhileAnEarlierOneIsOnlyOpen_IsAllowed()
    {
        // The bank's page closed and the purchase started again: the first may never be paid.
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        (await PurchaseAsync(client, token, id)).GetProperty("isBeingVerified").GetBoolean().ShouldBeFalse();

        await StartOkAsync(client, token);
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
