using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Common.Sms;
using Gym.Application.OnlinePayments.BuyPlanFromWallet;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// A member buys a plan in the app from their wallet: <c>POST /api/site/me/purchases/from-wallet</c>
/// (BUSINESS_RULES.md §18 <i>Paying from it</i>, task 18.5).
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class BuyPlanFromWalletTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string BuyPath = $"{PurchasesPath}/from-wallet";

    /// <summary>12 sessions at <see cref="OnlinePaymentTestBase.SessionPrice"/>.</summary>
    private const decimal TwelvePrice = 1_800_000m;

    private DateOnly Today => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    // ---- Bought ----

    [Fact]
    public async Task Buy_WithEnoughOnTheWallet_SellsThePlanPaidAndTakesItOffTheBalance()
    {
        var shop = await BuyerWithBalanceAsync(2_000_000m);

        using var response = await BuyAsync(shop);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.ReadJsonAsync();
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        body.GetProperty("subscriptionId").GetGuid().ShouldBe(plan.Id);
        body.GetProperty("sessionCount").GetInt32().ShouldBe(12);
        body.GetProperty("durationDays").GetInt32().ShouldBe(plan.DurationDays);
        body.GetProperty("amount").GetDecimal().ShouldBe(TwelvePrice);
        body.GetProperty("startDate").GetString().ShouldBe(Iso(Today));
        body.GetProperty("endDate").GetString().ShouldBe(Iso(plan.EndDate));
        body.GetProperty("balanceAfter").GetDecimal().ShouldBe(200_000m);

        plan.MemberId.ShouldBe(shop.Member.Id);
        plan.Price.ShouldBe(TwelvePrice);
        plan.StartDate.ShouldBe(Today);
        var paid = (await PaymentsAsync()).Single(payment => payment.SubscriptionId is not null);
        paid.SubscriptionId.ShouldBe(plan.Id);
        paid.Amount.ShouldBe(TwelvePrice);
        paid.Method.ShouldBe(PaymentMethod.Wallet);
        paid.WalletMemberId.ShouldBe(shop.Member.Id);
        paid.ReceivedByUserId.ShouldBeNull();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(200_000m);
    }

    [Fact]
    public async Task Buy_WithAPlanRunning_EachWaitsForTheOneBeforeUntilThreeWait()
    {
        var shop = await BuyerWithBalanceAsync(4 * TwelvePrice);
        await SellAtTheDeskAsync(shop.Desk, shop.DeskToken, shop.Member.Id);

        for (var waiting = 1; waiting <= OnlinePayment.MaxWaitingPlans; waiting++)
        {
            var next = (await PlansAsync())[^1].EndDate.AddDays(1);
            using var bought = await BuyAsync(shop, startDate: next);
            bought.StatusCode.ShouldBe(HttpStatusCode.OK, await bought.Content.ReadAsStringAsync(Ct));
            (await PlansAsync())[^1].StartDate.ShouldBe(next);
        }

        using var another = await BuyAsync(shop, startDate: (await PlansAsync())[^1].EndDate.AddDays(1));
        await ShouldFailAsync(another, HttpStatusCode.UnprocessableEntity, "OnlinePayments.TooManyPlansWaiting");
        (await PlansAsync()).Count.ShouldBe(4);
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(TwelvePrice);
    }

    // ---- With a discount code (§3 Discount codes, roadmap 17.8) ----

    [Fact]
    public async Task Buy_WithACode_TakesOnlyWhatIsLeftOffTheWallet()
    {
        // 20% off 1,800,000: a wallet that could not pay the full price is enough.
        var shop = await BuyerWithBalanceAsync(1_500_000m);
        var code = await TestDiscounts.AddAsync(Fixture);

        using var response = await BuyAsync(shop, amount: 1_440_000m, discountCode: " yalda ");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.ReadJsonAsync();
        body.GetProperty("amount").GetDecimal().ShouldBe(1_440_000m);
        body.GetProperty("discountAmount").GetDecimal().ShouldBe(360_000m);
        body.GetProperty("balanceAfter").GetDecimal().ShouldBe(60_000m);
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        (plan.Price, plan.DiscountAmount, plan.DiscountCodeId).ShouldBe((1_440_000m, 360_000m, code.Id));
        (await PaymentsAsync()).Single(payment => payment.SubscriptionId is not null).Amount.ShouldBe(1_440_000m);
    }

    [Fact]
    public async Task Buy_WithACodeSentTwice_BuysOnceAndUsesTheCodeOnce()
    {
        var shop = await BuyerWithBalanceAsync(4_000_000m);
        await TestDiscounts.AddAsync(Fixture, maxUses: 1);

        for (var i = 0; i < 2; i++)
        {
            using var response = await BuyAsync(shop, amount: 1_440_000m, isRepeat: i > 0, discountCode: "YALDA");
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        }

        (await PlansAsync()).ShouldHaveSingleItem();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(2_560_000m);
    }

    [Fact]
    public async Task Buy_WithACodeUsedBefore_IsRefusedAndTheMoneyStays()
    {
        var shop = await BuyerWithBalanceAsync(4_000_000m);
        await TestDiscounts.AddAsync(Fixture);
        using (var first = await BuyAsync(shop, amount: 1_440_000m, discountCode: "YALDA"))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var next = (await PlansAsync()).Single().EndDate.AddDays(1);
        using var again = await BuyAsync(shop, amount: 1_440_000m, startDate: next, discountCode: "YALDA");

        await ShouldFailAsync(again, HttpStatusCode.UnprocessableEntity, "Discounts.AlreadyUsed");
        (await PlansAsync()).ShouldHaveSingleItem();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(2_560_000m);
    }

    [Theory]
    [InlineData(1_800_000, "YALDA")]
    [InlineData(1_440_000, null)]
    public async Task Buy_TheAmountAndTheCodeDoNotAgree_SellsNothing(int amount, string? code)
    {
        // The member said yes to one price: neither a cheaper nor a dearer plan is sold in its place.
        var shop = await BuyerWithBalanceAsync(4_000_000m);
        await TestDiscounts.AddAsync(Fixture);

        using var response = await BuyAsync(shop, amount: amount, discountCode: code);

        await ShouldFailAsync(response, HttpStatusCode.Conflict, "OnlinePayments.OfferChanged");
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Buy_WhileTheGatewayIsClosedAndChargingIsOff_StillSpendsTheBalance()
    {
        // Neither switch is about this: no gateway is in it, and the balance is the member's own money.
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false);
        using var client = Fixture.CreateClient(new Dictionary<string, string?> { [$"{OnlinePaymentOptions.SectionName}:Enabled"] = "false" });
        var token = await SignInAsync(client);

        using var response = await BuyAsync(shop with { Client = client, Token = token });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await response.ReadJsonAsync()).GetProperty("balanceAfter").GetDecimal().ShouldBe(0m);
    }

    [Fact]
    public async Task Buy_WithTheReceiptAndTheWelcomeOn_AsksForBothOnce()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        await ExecuteAsync("UPDATE sms_settings SET enabled = true, subscription_receipt_enabled = true, welcome_enabled = true");
        var receipts = (RecordingSmsJobScheduler)Fixture.Services.GetRequiredService<ISubscriptionReceiptScheduler>();
        var welcomes = (RecordingSmsJobScheduler)Fixture.Services.GetRequiredService<IWelcomeScheduler>();
        receipts.Clear();
        welcomes.Clear();

        (await BuyAsync(shop)).Dispose();
        (await BuyAsync(shop)).Dispose();

        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        receipts.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(plan.Id);
        welcomes.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(plan.Id);
    }

    // ---- Sent twice, bought once ----

    [Fact]
    public async Task Buy_SentAgainAfterALostAnswer_AnswersWithThePlanAlreadyBought()
    {
        // Enough for two, and the member has no plan waiting: only the first day gives the repeat away.
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        using var first = await BuyAsync(shop);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var again = await BuyAsync(shop);

        again.StatusCode.ShouldBe(HttpStatusCode.OK, await again.Content.ReadAsStringAsync(Ct));
        (await BoughtAsync(again)).ShouldBe(await BoughtAsync(first));
        (await PlansAsync()).ShouldHaveSingleItem();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(3_200_000m);
    }

    [Fact]
    public async Task Buy_SentSixTimesAtOnce_BuysOnePlan()
    {
        var shop = await BuyerWithBalanceAsync(20_000_000m);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => BuyAsync(shop)));

        var plans = await PlansAsync();
        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.ReadJsonAsync()).GetProperty("subscriptionId").GetGuid().ShouldBe(plans[0].Id);
            response.Dispose();
        }

        plans.ShouldHaveSingleItem();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(18_200_000m);
    }

    [Fact]
    public async Task Buy_AnotherNumberForADayAlreadyBought_IsNotTakenForTheFirst()
    {
        // An old page left open: it asks for something else on the day the first plan took.
        var shop = await BuyerWithBalanceAsync(20_000_000m);
        (await BuyAsync(shop)).Dispose();

        using var other = await BuyAsync(shop, sessions: 16, amount: 2_400_000m);

        await ShouldFailAsync(other, HttpStatusCode.Conflict, "OnlinePayments.OfferChanged");
        (await PlansAsync()).ShouldHaveSingleItem().TotalSessions.ShouldBe(12);
    }

    [Fact]
    public async Task Buy_ForADayTheDeskJustSold_IsNotTakenForTheirs()
    {
        // The same plan at the same price, from the same wallet, but the desk sold it: the member has not
        // bought anything yet.
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        var sold = await SellAtTheDeskAsync(shop.Desk, shop.DeskToken, shop.Member.Id);
        using var paid = await SendAsync(
            shop.Desk, shop.DeskToken, HttpMethod.Post, $"/api/subscriptions/{sold}/payments", new { amount = 1_500_000m, method = "Wallet" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await BuyAsync(shop, sessions: 10, amount: 1_500_000m);

        await ShouldFailAsync(response, HttpStatusCode.Conflict, "OnlinePayments.OfferChanged");
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(3_500_000m);
    }

    [Fact]
    public async Task Buy_SentAgainAfterABankPaymentCameToo_StillAnswersWithItsOwnPlan()
    {
        // At the bank, back, bought from the wallet, no answer; then they paid at the bank after all.
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        var (_, authority) = await StartOkAsync(shop.Client, shop.Token, sessions: 16);
        using var first = await BuyAsync(shop);
        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync(Ct));
        Bank.Tell(authority, GatewayPaymentState.Paid);

        using var again = await BuyAsync(shop, isRepeat: true);

        again.StatusCode.ShouldBe(HttpStatusCode.OK, await again.Content.ReadAsStringAsync(Ct));
        (await BoughtAsync(again)).ShouldBe(await BoughtAsync(first));
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Buy_SentAgainAfterTheGymCancelledIt_IsNotBoughtAgain()
    {
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        (await BuyAsync(shop)).Dispose();
        await CancelAsync(shop, (await PlansAsync()).ShouldHaveSingleItem().Id);

        using var again = await BuyAsync(shop, isRepeat: true);

        await ShouldFailAsync(again, HttpStatusCode.UnprocessableEntity, "OnlinePayments.BoughtPlanCancelled");
        (await PlansAsync()).ShouldHaveSingleItem();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(5_000_000m);
    }

    [Fact]
    public async Task Buy_SentAgainWhenTheFirstNeverArrived_BuysIt()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);

        using var response = await BuyAsync(shop, isRepeat: true);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Buy_TwoDifferentPlansForTheSameDayAtOnce_BuysOne()
    {
        var shop = await BuyerWithBalanceAsync(20_000_000m);

        var responses = await Task.WhenAll(BuyAsync(shop), BuyAsync(shop, sessions: 16, amount: 2_400_000m));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        await ShouldFailAsync(responses.Single(response => response.StatusCode != HttpStatusCode.OK), HttpStatusCode.Conflict, "OnlinePayments.OfferChanged");
        foreach (var response in responses)
        {
            response.Dispose();
        }

        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(20_000_000m - plan.Price);
    }

    // ---- Never more than the balance ----

    [Fact]
    public async Task Buy_MoreThanTheBalance_IsRefusedAndWritesNothing()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice - 1);

        using var response = await BuyAsync(shop);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "Wallet.NotEnoughBalance");
        (await PlansAsync()).ShouldBeEmpty();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(TwelvePrice - 1);
    }

    [Fact]
    public async Task Buy_WhileTheDeskGivesTheBalanceBack_OnlyOneTakesIt()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);

        var responses = await Task.WhenAll(
            BuyAsync(shop),
            SendAsync(shop.Desk, shop.DeskToken, HttpMethod.Post, $"/api/members/{shop.Member.Id}/wallet/withdrawals",
                new { amount = TwelvePrice, method = "Cash", reason = "درخواست عضو", requestId = Guid.CreateVersion7() }));

        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        await ShouldFailAsync(responses.Single(response => !response.IsSuccessStatusCode), HttpStatusCode.UnprocessableEntity, "Wallet.NotEnoughBalance");
        foreach (var response in responses)
        {
            response.Dispose();
        }

        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(0m);
    }

    // ---- Only what they saw ----

    [Fact]
    public async Task Buy_AtAPriceChangedSince_IsRefusedAndWritesNothing()
    {
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice + 10_000m);

        using var response = await BuyAsync(shop);

        await ShouldFailAsync(response, HttpStatusCode.Conflict, "OnlinePayments.OfferChanged");
        (await PlansAsync()).ShouldBeEmpty();
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(5_000_000m);
    }

    [Fact]
    public async Task Buy_WhenAUsedUpPlanWouldBeClosedButTheOfferChanged_LeavesThatPlanAsItIs()
    {
        // A sale closes a used-up plan early. A refused one must not, though it has worked the dates out.
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        var planId = await SellAtTheDeskAsync(shop.Desk, shop.DeskToken, shop.Member.Id);
        await ExecuteAsync($"UPDATE subscriptions SET used_sessions = total_sessions, start_date = start_date - 5, end_date = end_date - 5 WHERE id = '{planId}'");
        var before = (await PlansAsync()).ShouldHaveSingleItem();

        using var response = await BuyAsync(shop, amount: 1m);

        await ShouldFailAsync(response, HttpStatusCode.Conflict, "OnlinePayments.OfferChanged");
        (await PlansAsync()).ShouldHaveSingleItem().EndDate.ShouldBe(before.EndDate);
    }

    // ---- Who may buy: §17's rules ----

    [Fact]
    public async Task Buy_AMemberDeactivatedSinceTheySignedIn_IsRefused()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        await DeactivateAsync(shop.Member.Id);

        using var response = await BuyAsync(shop);

        await ShouldFailAsync(response, HttpStatusCode.Forbidden, "Coaching.MemberInactive");
    }

    [Fact]
    public async Task Buy_ASiteUser_IsSentToTheDeskForTheirFirstPlan()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice);
        var member = await AddSiteUserAsync();
        using var client = Fixture.CreateClient();
        var token = await SignInAsync(client);

        using var response = await BuyAsync(new Buyer(member, client, token, client, token));

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.MembersOnly");
    }

    [Fact]
    public async Task Buy_AfterOnePaidAtTheBankAndNeverCameBack_RecordsThatOneInstead()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        var (_, authority) = await StartOkAsync(shop.Client, shop.Token, sessions: 16);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        using var response = await BuyAsync(shop);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierPaymentRecorded");
        (await PlansAsync()).ShouldHaveSingleItem().TotalSessions.ShouldBe(16);
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(TwelvePrice);
    }

    [Fact]
    public async Task Buy_AsTheirPaidReturnFromTheBankArrives_LeavesOnePlanAndTheWalletAlone()
    {
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        var (_, authority) = await StartOkAsync(shop.Client, shop.Token, sessions: 16);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        var buying = Enumerable.Range(0, 3).Select(_ => BuyAsync(shop)).ToList();
        await Task.WhenAll([.. buying, .. Enumerable.Range(0, 3).Select(_ => ReturnAsync(shop.Desk, authority))]);

        foreach (var response in buying)
        {
            (await response).IsSuccessStatusCode.ShouldBeFalse();
            (await response).Dispose();
        }

        (await PlansAsync()).ShouldHaveSingleItem().TotalSessions.ShouldBe(16);
        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(5_000_000m);
    }

    [Fact]
    public async Task Buy_WhileTheBankDoesNotAnswerAboutAnEarlierOne_GoesOn()
    {
        // Given up at the bank or paid, nobody can say. The wallet does not wait for the gateway.
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        var (id, authority) = await StartOkAsync(shop.Client, shop.Token, sessions: 16);
        Bank.Tell(authority, GatewayPaymentState.Unknown);

        using var response = await BuyAsync(shop);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await PlansAsync()).ShouldHaveSingleItem().TotalSessions.ShouldBe(12);

        // It had been paid after all: the plan from the wallet stays the only one, and that money goes back.
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(shop.Client, authority);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.NotAccepted);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Buy_WhileAnEarlierPaymentIsBeingVerified_IsRefused()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        var (id, _) = await StartOkAsync(shop.Client, shop.Token);
        await AcceptedAndUnheardAsync(id);

        using var response = await BuyAsync(shop);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierPaymentUnsettled");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(31)]
    public async Task Buy_ANumberNoPlanHas_IsRefused(int sessions)
    {
        var shop = await BuyerWithBalanceAsync(20_000_000m);

        using var response = await BuyAsync(shop, sessions, sessions * SessionPrice);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Buy_WithoutSigningInOrWithAStaffToken_IsRefused()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);

        using var nobody = await shop.Client.PostAsync(BuyPath, content: null, Ct);
        using var desk = await BuyAsync(shop with { Client = shop.Desk, Token = shop.DeskToken });

        nobody.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        desk.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PlansAsync()).ShouldBeEmpty();
    }

    // ---- Afterwards, at the desk ----

    [Fact]
    public async Task Cancel_APlanBoughtFromTheWallet_PutsTheMoneyBackOnIt()
    {
        var shop = await BuyerWithBalanceAsync(TwelvePrice);
        (await BuyAsync(shop)).Dispose();
        var plan = (await PlansAsync()).ShouldHaveSingleItem();

        await CancelAsync(shop, plan.Id);

        (await TestWallets.BalanceAsync(shop.Desk, shop.DeskToken, shop.Member.Id)).ShouldBe(TwelvePrice);

        // The day is free again, so the same purchase is a new one and not the cancelled plan's.
        using var again = await BuyAsync(shop);
        again.StatusCode.ShouldBe(HttpStatusCode.OK, await again.Content.ReadAsStringAsync(Ct));
        (await again.ReadJsonAsync()).GetProperty("subscriptionId").GetGuid().ShouldNotBe(plan.Id);
    }

    [Fact]
    public async Task SalesHistory_BoughtInTheAppAndPaidFromTheWalletAtTheDesk_TellsThemApart()
    {
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        (await BuyAsync(shop)).Dispose();
        var bought = (await PlansAsync()).ShouldHaveSingleItem().Id;
        var sold = await SellAtTheDeskAsync(shop.Desk, shop.DeskToken, shop.Member.Id);
        using var paid = await SendAsync(
            shop.Desk, shop.DeskToken, HttpMethod.Post, $"/api/subscriptions/{sold}/payments", new { amount = 1_500_000m, method = "Wallet" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        var today = Iso(Today);
        var sales = (await GetOkAsync(shop.Desk, shop.DeskToken, $"/api/sales?From={today}&To={today}&Page=1&PageSize=10")).GetProperty("items")
            .EnumerateArray().ToDictionary(row => row.GetProperty("id").GetGuid());
        var payments = (await GetOkAsync(shop.Desk, shop.DeskToken, $"/api/payments?From={today}&To={today}&Method=Wallet&Page=1&PageSize=10"))
            .GetProperty("items").EnumerateArray().ToDictionary(row => row.GetProperty("targetId").GetGuid());

        sales[bought].GetProperty("boughtFromWallet").GetBoolean().ShouldBeTrue();
        // «درگاه» is another thing: cancelling that one leaves money for the Owner to send (§17).
        sales[bought].GetProperty("boughtOnline").GetBoolean().ShouldBeFalse();
        sales[bought].GetProperty("recordedByFullName").ValueKind.ShouldBe(JsonValueKind.Null);
        sales[sold].GetProperty("boughtFromWallet").GetBoolean().ShouldBeFalse();
        payments[bought].GetProperty("receivedByFullName").ValueKind.ShouldBe(JsonValueKind.Null);
        payments[sold].GetProperty("receivedByFullName").GetString().ShouldNotBeNullOrEmpty();
    }

    // ---- The database's own guard ----

    [Theory]
    [InlineData("a charge nobody took", "subscription_id IS NULL", true)]
    [InlineData("a desk payment nobody took", "method = 'Cash' AND subscription_id IS NOT NULL", true)]
    [InlineData("money put back on a wallet by nobody", "kind = 'Refund'", true)]
    [InlineData("a plan paid from the wallet with nobody at the desk", "method = 'Wallet' AND kind = 'Payment'", false)]
    public async Task Database_APaymentWithoutAReceiver_IsOnlyWhatAMemberPaidThemselves(string what, string which, bool isRefused)
    {
        var shop = await BuyerWithBalanceAsync(5_000_000m);
        var plan = await SellAtTheDeskAsync(shop.Desk, shop.DeskToken, shop.Member.Id);
        foreach (var method in new[] { "Cash", "Wallet" })
        {
            using var paid = await SendAsync(
                shop.Desk, shop.DeskToken, HttpMethod.Post, $"/api/subscriptions/{plan}/payments", new { amount = 100_000m, method });
            paid.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        await CancelAsync(shop, plan);

        var update = () => ExecuteAsync($"UPDATE payments SET received_by_user_id = NULL WHERE {which}");

        if (isRefused)
        {
            (await Should.ThrowAsync<PostgresException>(update, what)).ConstraintName.ShouldBe("ck_payments_received_by");
        }
        else
        {
            await update();
            (await PaymentsAsync()).Count(payment => payment.ReceivedByUserId is null).ShouldBe(1);
        }
    }

    // ---- Helpers ----

    private sealed record Buyer(Member Member, HttpClient Client, string Token, HttpClient Desk, string DeskToken);

    /// <summary>A member signed in on the site, whose wallet the desk has charged.</summary>
    private async Task<Buyer> BuyerWithBalanceAsync(decimal balance)
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ConfigureAsync(Fixture);
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, balance);

        return new Buyer(member, client, token, desk, deskToken);
    }

    private Task<HttpResponseMessage> BuyAsync(
        Buyer buyer, int sessions = 12, decimal amount = TwelvePrice, DateOnly? startDate = null, bool isRepeat = false,
        string? discountCode = null) =>
            SendAsync(buyer.Client, buyer.Token, HttpMethod.Post, BuyPath,
                new { sessionCount = sessions, amount, startDate = startDate ?? Today, isRepeat, discountCode });

    /// <summary>As values: an amount just worked out and the same one read back are spelled apart (0 and 0.00).</summary>
    private static async Task<BoughtFromWalletResponse> BoughtAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<BoughtFromWalletResponse>(Ct)).ShouldNotBeNull();

    private static async Task CancelAsync(Buyer shop, Guid planId)
    {
        using var cancelled = await SendAsync(
            shop.Desk, shop.DeskToken, HttpMethod.Post, $"/api/subscriptions/{planId}/cancel", new { reason = "پشیمان شد" });
        cancelled.IsSuccessStatusCode.ShouldBeTrue(await cancelled.Content.ReadAsStringAsync(Ct));
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
