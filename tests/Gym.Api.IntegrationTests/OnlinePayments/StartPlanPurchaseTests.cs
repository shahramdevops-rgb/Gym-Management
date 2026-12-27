using System.Globalization;
using System.Net;

using Gym.Api.Configuration;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.OnlinePayments.StartPlanPurchase;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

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
        // The first day, which the page compares with what it showed.
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today();
        body.GetProperty("startDate").GetString().ShouldBe(today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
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

    // ---- The purchases before this one (accepted by the developer, 1405/10/04) ----

    [Fact]
    public async Task Start_AfterAnEarlierOneWasPaidAndNobodyCameBack_RecordsThatOneInstead()
    {
        // Paid, and the browser closed before the return: they see no plan and press «خرید پلن» again.
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token, sessions: 16);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        using (var response = await StartAsync(client, token, sessions: 16))
        {
            await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierPaymentRecorded");
        }

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem().TotalSessions.ShouldBe(16);
        (await PaymentsAsync()).ShouldHaveSingleItem();

        // They know now, so buying the next plan on purpose is theirs to do.
        await StartOkAsync(client, token);
    }

    [Fact]
    public async Task Start_AfterSeveralOpenOnes_FindsThePaidOneAmongThem()
    {
        var (_, client, token) = await BuyerAsync();
        var (paid, authority) = await StartOkAsync(client, token);
        await StartOkAsync(client, token);
        await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierPaymentRecorded");
        (await RowAsync(paid)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Start_WhenAnotherMembersPaymentIsOpen_LeavesItAlone()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await AddMemberAsync("+989127654321");
        using var other = Fixture.CreateClient();

        await StartOkAsync(other, await SignInAsync(other, "+989127654321"));

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Start_WhenTheEarlierOnesVerificationIsNotHeard_IsRefused()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        using var asking = ClientWith(new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Paid, OnStart = Opened });

        using var response = await StartAsync(asking, token);

        // The gym has said yes to that money, so this is the member's plan as soon as the bank answers.
        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierPaymentUnsettled");
        (await RowAsync(id)).AcceptedAt.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(GatewayPaymentState.Unknown)]
    [InlineData(GatewayPaymentState.Failed)]
    public async Task Start_WhenTheEarlierOneIsNotKnownToBePaid_GoesOn(GatewayPaymentState state)
    {
        // One the gateway never answers about stays open for a week: it must not stop the member for as long.
        var (_, client, token) = await BuyerAsync();
        await StartOkAsync(client, token);
        using var asking = ClientWith(new ScriptedPaymentGateway { OnAsk = _ => state, OnStart = Opened });

        await StartOkAsync(asking, token);
    }

    [Fact]
    public async Task Start_WhenAskingAboutTheEarlierOneFails_GoesOn()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        using var asking = ClientWith(new ScriptedPaymentGateway
        {
            OnAsk = _ => throw new InvalidOperationException("Not an answer."),
            OnStart = Opened,
        });

        await StartOkAsync(asking, token);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Start_AfterManyGivenUp_AsksAboutTheNewestFewOnly()
    {
        var (_, client, token) = await BuyerAsync();
        var started = new List<string>();
        for (var i = 0; i < StartPlanPurchaseHandler.EarlierAsked + 2; i++)
        {
            started.Add((await StartOkAsync(client, token)).Authority);
        }

        var gateway = new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.InBank, OnStart = Opened };
        using var asking = ClientWith(gateway);

        await StartOkAsync(asking, token);

        gateway.Asked.ShouldBe(Enumerable.Reverse(started).Take(StartPlanPurchaseHandler.EarlierAsked));
    }

    [Fact]
    public async Task Start_WhenTheGatewayHangs_StopsAskingAndGoesOn()
    {
        var (_, client, token) = await BuyerAsync();
        await StartOkAsync(client, token);
        await StartOkAsync(client, token);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var gateway = new ScriptedPaymentGateway
        {
            OnAsk = _ =>
            {
                time.Advance(TimeSpan.FromSeconds(15));

                return GatewayPaymentState.Unknown;
            },
            OnStart = Opened,
        };
        using var asking = ClientWith(gateway, time);

        await StartOkAsync(asking, token);

        // The member is waiting: one question that ran out of time is enough.
        gateway.Asked.ShouldHaveSingleItem();
    }

    private static GatewayStart Opened(GatewayPaymentRequest request) => new($"F{request.OrderId:N}", "/bank");

    private HttpClient ClientWith(ScriptedPaymentGateway gateway, TimeProvider? time = null) => Fixture.CreateClient(
        new Dictionary<string, string?>(),
        builder => builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<IPaymentGateway>(_ => gateway));
            if (time is not null)
            {
                services.Replace(ServiceDescriptor.Singleton(time));
            }
        }));

    [Fact]
    public async Task Start_WithThreePlansWaitingToStart_IsRefused()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellWithWaitingAsync(desk, deskToken, member.Id, waiting: 2);
        using (var withTwoWaiting = await StartAsync(client, token))
        {
            withTwoWaiting.StatusCode.ShouldBe(HttpStatusCode.OK, "one running and two waiting leave room for one more.");
        }

        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var response = await StartAsync(client, token);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.TooManyPlansWaiting");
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
        using var client = ClientWith(gateway);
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
