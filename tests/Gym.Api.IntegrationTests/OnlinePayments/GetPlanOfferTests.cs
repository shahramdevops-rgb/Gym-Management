using System.Globalization;
using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// What the buying page opens with: <c>GET /api/site/me/purchases/offer</c> (BUSINESS_RULES.md §17,
/// task 17.3).
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class GetPlanOfferTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private DateOnly Today => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    [Fact]
    public async Task Offer_AMemberWithNoPlan_StartsTodayFromTwelveSessions()
    {
        var (_, client, token) = await BuyerAsync();

        var offer = await OfferAsync(client, token);

        Refusal(offer).ShouldBeNull();
        offer.GetProperty("sessionPrice").GetDecimal().ShouldBe(SessionPrice);
        offer.GetProperty("suggestedSessions").GetInt32().ShouldBe(12);
        offer.GetProperty("startDate").GetString().ShouldBe(Iso(Today));
        offer.GetProperty("minSessions").GetInt32().ShouldBe(Subscription.MinSessionCount);
        offer.GetProperty("maxSessions").GetInt32().ShouldBe(Subscription.MaxSessionCount);
        offer.GetProperty("durations").EnumerateArray()
            .Select(row => (row.GetProperty("maxSessions").GetInt32(), row.GetProperty("days").GetInt32()))
            .ShouldBe(Subscription.DurationTable);
    }

    [Fact]
    public async Task Offer_WithAPlanRunning_SuggestsItsSessionsAndStartsAfterIt()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);

        var offer = await OfferAsync(client, token);

        Refusal(offer).ShouldBeNull();
        offer.GetProperty("suggestedSessions").GetInt32().ShouldBe(10);
        offer.GetProperty("startDate").GetString().ShouldBe(Iso((await PlansAsync()).ShouldHaveSingleItem().EndDate.AddDays(1)));
    }

    [Fact]
    public async Task Offer_WithAUsedUpPlan_StartsTodayAndLeavesThatPlanAsItIs()
    {
        // Only a sale closes a used-up plan early; looking at the page must not.
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var planId = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        await ExecuteAsync($"UPDATE subscriptions SET used_sessions = total_sessions, start_date = start_date - 5, end_date = end_date - 5 WHERE id = '{planId}'");
        var before = (await PlansAsync()).ShouldHaveSingleItem();

        var offer = await OfferAsync(client, token);

        offer.GetProperty("startDate").GetString().ShouldBe(Iso(Today));
        var after = (await PlansAsync()).ShouldHaveSingleItem();
        after.EndDate.ShouldBe(before.EndDate);
        after.Version.ShouldBe(before.Version);

        // And what it promised is what buying gives.
        var (_, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, Application.Common.Gateway.GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);
        (await PlansAsync())[^1].StartDate.ShouldBe(Today);
    }

    [Fact]
    public async Task Offer_WithPlansWaitingToStart_StartsAfterTheLastOfThem()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellWithWaitingAsync(desk, deskToken, member.Id, waiting: 2);

        var offer = await OfferAsync(client, token);

        Refusal(offer).ShouldBeNull();
        offer.GetProperty("startDate").GetString().ShouldBe(Iso((await PlansAsync())[^1].EndDate.AddDays(1)));
    }

    [Fact]
    public async Task Offer_WithThreePlansWaitingToStart_SaysWhyNot()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellWithWaitingAsync(desk, deskToken, member.Id, waiting: 3);

        Refusal(await OfferAsync(client, token)).ShouldBe("OnlinePayments.TooManyPlansWaiting");
    }

    [Fact]
    public async Task Offer_ASiteUser_SaysToComeToTheDesk()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice);
        await AddSiteUserAsync();
        using var client = Fixture.CreateClient();

        Refusal(await OfferAsync(client, await SignInAsync(client))).ShouldBe("OnlinePayments.MembersOnly");
    }

    [Fact]
    public async Task Offer_WhileAnEarlierPaymentIsBeingVerified_SaysSo()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        await AcceptedAndUnheardAsync(id);

        Refusal(await OfferAsync(client, token)).ShouldBe("OnlinePayments.EarlierPaymentUnsettled");
    }

    [Fact]
    public async Task Offer_WhileBuyingIsClosed_SaysSo()
    {
        await BuyerAsync();
        using var client = Fixture.CreateClient(new Dictionary<string, string?> { [$"{OnlinePaymentOptions.SectionName}:Enabled"] = "false" });

        Refusal(await OfferAsync(client, await SignInAsync(client))).ShouldBe("OnlinePayments.Closed");
    }

    // ---- With money on their wallet (BUSINESS_RULES.md §18, task 18.5) ----

    [Fact]
    public async Task Offer_WithNothingOnTheWallet_DoesNotSpeakOfOne()
    {
        var (_, client, token) = await BuyerAsync();
        await TestWallets.ConfigureAsync(Fixture);

        var offer = await OfferAsync(client, token);

        offer.GetProperty("canPayOnline").GetBoolean().ShouldBeTrue();
        offer.GetProperty("wallet").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Offer_WithABalance_SaysHowMuchAndWhetherTheDeskTakesMore(bool isEnabled)
    {
        var (member, client, token) = await BuyerAsync();
        await ChargeAsync(member.Id, 100_000m);
        await TestWallets.ConfigureAsync(Fixture, isEnabled);

        var offer = await OfferAsync(client, token);

        Refusal(offer).ShouldBeNull();
        offer.GetProperty("wallet").GetProperty("balance").GetDecimal().ShouldBe(100_000m);
        offer.GetProperty("wallet").GetProperty("canBeCharged").GetBoolean().ShouldBe(isEnabled);
    }

    [Theory]
    [InlineData(5 * 150_000, null)]
    [InlineData((5 * 150_000) - 1, "OnlinePayments.Closed")]
    public async Task Offer_WhileTheGatewayIsClosed_IsOpenOnlyToAWalletThatHoldsTheSmallestPlan(int balance, string? refusal)
    {
        var (member, _, _) = await BuyerAsync();
        await ChargeAsync(member.Id, balance);
        using var client = Fixture.CreateClient(new Dictionary<string, string?> { [$"{OnlinePaymentOptions.SectionName}:Enabled"] = "false" });

        var offer = await OfferAsync(client, await SignInAsync(client));

        Refusal(offer).ShouldBe(refusal);
        offer.GetProperty("canPayOnline").GetBoolean().ShouldBeFalse();
    }

    private async Task ChargeAsync(Guid memberId, decimal amount)
    {
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ConfigureAsync(Fixture);
        await TestWallets.ChargeOkAsync(desk, deskToken, memberId, amount);
    }

    [Fact]
    public async Task Offer_BeforeTheOwnerSetsAPrice_HasNoPriceAndSaysSo()
    {
        await AddMemberAsync();
        using var client = Fixture.CreateClient();

        var offer = await OfferAsync(client, await SignInAsync(client));

        Refusal(offer).ShouldBe("Pricing.SessionPriceNotSet");
        offer.GetProperty("sessionPrice").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Offer_WithoutSigningIn_IsRefused()
    {
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync($"{PurchasesPath}/offer", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<JsonElement> OfferAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, $"{PurchasesPath}/offer");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await response.ReadJsonAsync();
    }

    private static string? Refusal(JsonElement offer) => offer.GetProperty("refusal").GetString();

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
