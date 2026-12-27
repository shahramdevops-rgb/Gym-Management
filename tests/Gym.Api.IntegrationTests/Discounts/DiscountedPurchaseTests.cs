using System.Net;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.OnlinePayments;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common.Gateway;
using Gym.Domain.Payments;

namespace Gym.Api.IntegrationTests.Discounts;

/// <summary>A plan bought in the app with a code (BUSINESS_RULES.md §3 <i>Discount codes</i> and §17, roadmap 17.8).</summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class DiscountedPurchaseTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string OtherPhone = "+989121234568";

    [Fact]
    public async Task Preview_TheMembersOwn_ShowsThePriceBeforeAndAfter()
    {
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture);

        var price = await GetOkAsync(client, token, $"{PurchasesPath}/discounted-price?code=yalda&sessionCount=12");

        price.GetProperty("fullPrice").GetDecimal().ShouldBe(1_800_000m);
        price.GetProperty("discountAmount").GetDecimal().ShouldBe(360_000m);
        price.GetProperty("price").GetDecimal().ShouldBe(1_440_000m);
    }

    [Theory]
    [InlineData("code=&sessionCount=12", HttpStatusCode.UnprocessableEntity, "Discounts.NotFound")]
    [InlineData("code=NOROOZ&sessionCount=12", HttpStatusCode.UnprocessableEntity, "Discounts.NotFound")]
    [InlineData("code=%00&sessionCount=12", HttpStatusCode.UnprocessableEntity, "Discounts.NotFound")]
    [InlineData("code=YALDA&sessionCount=4", HttpStatusCode.BadRequest, "Subscriptions.SessionCountTooLow")]
    public async Task Preview_WhatCannotBe_SaysWhy(string query, HttpStatusCode status, string error)
    {
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture);

        using var response = await SendAsync(client, token, HttpMethod.Get, $"{PurchasesPath}/discounted-price?{query}");

        await ShouldFailAsync(response, status, error);
    }

    [Fact]
    public async Task Buy_WithACode_PaysWhatIsLeftAndWritesTheThreeFigures()
    {
        var (_, client, token) = await BuyerAsync();
        var code = await TestDiscounts.AddAsync(Fixture);

        var (id, authority) = await StartWithCodeAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        (await RowAsync(id)).Amount.ShouldBe(1_440_000m);
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        (plan.FullPrice, plan.DiscountAmount, plan.Price, plan.DiscountCodeId).ShouldBe((1_800_000m, 360_000m, 1_440_000m, code.Id));
        (await PaymentsAsync()).ShouldHaveSingleItem().Amount.ShouldBe(1_440_000m);
        var shown = await PurchaseAsync(client, token, id);
        shown.GetProperty("amount").GetDecimal().ShouldBe(1_440_000m);
        shown.GetProperty("discountAmount").GetDecimal().ShouldBe(360_000m);
    }

    [Fact]
    public async Task Start_WithACodeThatDoesNotFit_NeverReachesTheBank()
    {
        var (_, client, token) = await BuyerAsync();

        using var response = await StartWithAsync(client, token, "NOROOZ");

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "Discounts.NotFound");
    }

    [Fact]
    public async Task Return_ACodeStoppedAndExpiredMeanwhile_StillHolds()
    {
        var (_, client, token) = await BuyerAsync();
        var code = await TestDiscounts.AddAsync(Fixture);
        var (_, authority) = await StartWithCodeAsync(client, token);
        await ExecuteAsync($"UPDATE discount_codes SET last_day = '2020-01-01', stopped_at = now() WHERE id = '{code.Id}'");

        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        (await PlansAsync()).ShouldHaveSingleItem().Price.ShouldBe(1_440_000m);
    }

    [Fact]
    public async Task Start_TheLastUseIsAtTheBank_IsRefusedForAnotherUntilItsHoldEnds()
    {
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture, maxUses: 1);
        var (id, _) = await StartWithCodeAsync(client, token);
        await AddMemberAsync(OtherPhone);
        var otherToken = await SignInAsync(client, OtherPhone);

        using (var held = await StartWithAsync(client, otherToken, "YALDA"))
        {
            await ShouldFailAsync(held, HttpStatusCode.UnprocessableEntity, "Discounts.UsedUp");
        }

        // The one who holds it may start again: someone who gave up is not in their own way.
        await StartWithCodeAsync(client, token);
        await ExecuteAsync("UPDATE online_payments SET started_at = started_at - interval '31 minutes'");

        using var free = await StartWithAsync(client, otherToken, "YALDA");
        free.StatusCode.ShouldBe(HttpStatusCode.OK, await free.Content.ReadAsStringAsync(Ct));
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Start_OneWhoseEarlierPaymentIsStillOpenHasBought_CountsAsOneUse()
    {
        // They went to the bank twice and paid the second time: one plan, and one of the two uses.
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture, maxUses: 2);
        await StartWithCodeAsync(client, token);
        var (_, authority) = await StartWithCodeAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);
        await AddMemberAsync(OtherPhone);

        await StartWithCodeAsync(client, await SignInAsync(client, OtherPhone));

        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Start_TheLastUseByManyAtOnce_IsHeldByOne()
    {
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture, maxUses: 1);
        var tokens = new List<string> { token };
        for (var i = 1; i < 5; i++)
        {
            await AddMemberAsync($"+98912123457{i}");
            tokens.Add(await SignInAsync(client, $"+98912123457{i}"));
        }

        var responses = await Task.WhenAll(tokens.Select(each => StartWithAsync(client, each, "YALDA")));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Return_TwoPaymentsWithTheSameCode_WriteOnePlanAndSendTheOtherBack()
    {
        // Two tabs, both paid: the code is one use, and the second payment is a plan bought twice (§17).
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture);
        var first = await StartWithCodeAsync(client, token);
        var second = await StartWithCodeAsync(client, token);
        Bank.Tell(first.Authority, GatewayPaymentState.Paid);
        Bank.Tell(second.Authority, GatewayPaymentState.Paid);

        await Task.WhenAll(ReturnAsync(client, first.Authority), ReturnAsync(client, second.Authority));

        (await PlansAsync()).ShouldHaveSingleItem();
        new[] { (await RowAsync(first.Id)).Status, (await RowAsync(second.Id)).Status }
            .ShouldBe([OnlinePaymentStatus.Paid, OnlinePaymentStatus.NotAccepted], ignoreOrder: true);
    }

    [Fact]
    public async Task Return_VerifiedMoneyWhoseCodeWasUsedSince_WritesNoSecondPlanAndStaysOpen()
    {
        // Verified means the gym holds this money, so it is not sent back by itself: a person decides.
        var (_, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture);
        var (firstId, first) = await StartWithCodeAsync(client, token);
        var (_, second) = await StartWithCodeAsync(client, token);
        Bank.Tell(second, GatewayPaymentState.Paid);
        await ReturnAsync(client, second);
        Bank.Tell(first, GatewayPaymentState.Verified);

        await ReturnAsync(client, first);

        (await PlansAsync()).ShouldHaveSingleItem();
        (await RowAsync(firstId)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task DeskSale_WithACodeWhoseMoneyIsAccepted_IsRefused()
    {
        // The plan of that money may be written any minute, and one member has one plan with a code.
        var (member, client, token) = await BuyerAsync();
        await TestDiscounts.AddAsync(Fixture);
        var (id, authority) = await StartWithCodeAsync(client, token);
        await AcceptedAndUnheardAsync(id);
        var (desk, deskToken, _) = await DeskAsync();

        using (var sale = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions", new { sessionCount = 10, discountCode = "YALDA" }))
        {
            await ShouldFailAsync(sale, HttpStatusCode.UnprocessableEntity, "Discounts.AlreadyUsed");
        }

        Bank.Tell(authority, GatewayPaymentState.Verified);
        await ReturnAsync(client, authority);
        (await PlansAsync()).ShouldHaveSingleItem().Price.ShouldBe(1_440_000m);
    }

    private static Task<HttpResponseMessage> StartWithAsync(HttpClient client, string token, string code) =>
        SendAsync(client, token, HttpMethod.Post, PurchasesPath, new { sessionCount = 12, discountCode = code });

    private async Task<(Guid Id, string Authority)> StartWithCodeAsync(HttpClient client, string token)
    {
        using var response = await StartWithAsync(client, token, "YALDA");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var id = (await response.ReadJsonAsync()).GetProperty("id").GetGuid();

        return (id, (await RowAsync(id)).Authority.ShouldNotBeNull());
    }
}
