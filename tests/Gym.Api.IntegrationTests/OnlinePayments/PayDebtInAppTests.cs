using System.Globalization;
using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Common.Sms;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Npgsql;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// A member pays what they owe in the app (task 17.7): at the gateway, <c>POST
/// /api/site/me/debt/payments</c> (BUSINESS_RULES.md §17 <i>Paying a debt</i>), or from their wallet,
/// <c>POST /api/site/me/debt/from-wallet</c> (§18 <i>Paying from it</i>); and what is different about
/// giving that money back.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class PayDebtInAppTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string DebtPath = "/api/site/me/debt";
    private const string OnlinePath = $"{DebtPath}/payments";
    private const string FromWalletPath = $"{DebtPath}/from-wallet";

    /// <summary>10 sessions at <see cref="OnlinePaymentTestBase.SessionPrice"/>.</summary>
    private const decimal PlanPrice = 1_500_000m;
    private const decimal CardioPrice = 40_000m;
    private const decimal AnalysisPrice = 200_000m;
    private const decimal OrderPrice = 60_000m;

    // ---- What the app is told ----

    [Fact]
    public async Task Debt_OfEveryKind_SaysWhatIsPaidInTheApp()
    {
        var debtor = await DebtorAsync(balance: 100_000m);

        var debt = await GetOkAsync(debtor.Site, debtor.Token, DebtPath);

        debt.GetProperty("total").GetDecimal().ShouldBe(PlanPrice + CardioPrice + AnalysisPrice + OrderPrice);
        debt.GetProperty("canPayOnline").GetBoolean().ShouldBeTrue();
        debt.GetProperty("walletBalance").GetDecimal().ShouldBe(100_000m);
        debt.GetProperty("isBeingVerified").GetBoolean().ShouldBeFalse();
        debt.GetProperty("items").EnumerateArray()
            .ToDictionary(item => item.GetProperty("id").GetGuid(), item => item.GetProperty("canPayInApp").GetBoolean())
            .ShouldBe(
                new Dictionary<Guid, bool>
                {
                    [debtor.Plan.Id] = true,
                    [debtor.Cardio.Id] = true,
                    [debtor.Analysis.Id] = false,
                    [debtor.Order.Id] = true,
                },
                ignoreOrder: true);
    }

    // ---- At the gateway ----

    [Fact]
    public async Task PayOnline_TwoItemsReturnedTwice_PaysEachOnceAndNothingElse()
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Plan, debtor.Order);
        (await PaymentsAsync()).ShouldBeEmpty("nothing is paid before the bank says so.");
        Bank.Tell(authority, GatewayPaymentState.Paid);

        var landed = await ReturnAsync(debtor.Site, authority);
        await ReturnAsync(debtor.Site, authority);

        landed.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}?debt=1");
        var payments = await PaymentsAsync();
        payments.ToDictionary(payment => payment.SubscriptionId ?? payment.CafeOrderId ?? Guid.Empty, payment => payment.Amount)
            .ShouldBe(new Dictionary<Guid, decimal> { [debtor.Plan.Id] = PlanPrice, [debtor.Order.Id] = OrderPrice }, ignoreOrder: true);
        payments.ShouldAllBe(payment => payment.Method == PaymentMethod.Online && payment.ReceivedByUserId == null
            && payment.SettlementId == id && payment.ReferenceNumber != null && payment.WalletMemberId == null);
        var row = await RowAsync(id);
        (row.Status, row.Amount).ShouldBe((OnlinePaymentStatus.Paid, PlanPrice + OrderPrice));
        payments.ShouldContain(payment => payment.Id == row.PaymentId);
        (await OwedAsync(debtor)).ShouldBe([debtor.Cardio.Id, debtor.Analysis.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task PayOnline_ReturnedSixTimesAtOnce_IsPaidOnce()
    {
        var debtor = await DebtorAsync();
        var (_, authority) = await StartOkAsync(debtor, debtor.Plan, debtor.Cardio);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ReturnAsync(debtor.Site, authority)));

        (await PaymentsAsync()).Sum(payment => payment.Amount).ShouldBe(PlanPrice + CardioPrice);
    }

    [Fact]
    public async Task PayOnline_Paid_SaysOnItsPageWhatIsStillOwed()
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Order);

        var open = await PurchaseAsync(debtor.Site, debtor.Token, id);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(debtor.Site, authority);
        var paid = await PurchaseAsync(debtor.Site, debtor.Token, id);

        (open.GetProperty("purpose").GetString(), open.GetProperty("status").GetString()).ShouldBe(("Debt", "Open"));
        open.GetProperty("settledDebt").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("status").GetString().ShouldBe("Paid");
        paid.GetProperty("amount").GetDecimal().ShouldBe(OrderPrice);
        paid.GetProperty("settledDebt").GetDecimal().ShouldBe(OrderPrice);
        paid.GetProperty("remainingDebt").GetDecimal().ShouldBe(PlanPrice + CardioPrice + AnalysisPrice);
        paid.GetProperty("sessionCount").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("startDate").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("walletBalance").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task PayOnline_CancelledAtTheBank_IsStillOwed()
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Plan);
        Bank.Tell(authority, GatewayPaymentState.Failed);

        var landed = await ReturnAsync(debtor.Site, authority, status: "NOK");

        landed.Query.ShouldBe("?debt=1&cancelled=1");
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
        (await PaymentsAsync()).ShouldBeEmpty();
        (await OwedAsync(debtor)).ShouldContain(debtor.Plan.Id);
    }

    /// <summary>The desk was paid, or cancelled the order, while the member was at the bank: the bank gives it all back.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PayOnline_AnItemPaidOrCancelledMeanwhile_IsNotAccepted(bool paidAtTheDesk)
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Plan, debtor.Order);
        await (paidAtTheDesk ? PayAtTheDeskAsync(debtor, debtor.Order.Id, 10_000m) : CancelOrderAsync(debtor));
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(debtor.Site, authority);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.NotAccepted);
        (await PaymentsAsync()).ShouldAllBe(payment => payment.Method == PaymentMethod.Cash);
    }

    /// <summary>
    /// The gym had said yes to the money when the desk was paid for the same order: it is neither lost nor
    /// taken twice, but on the member's wallet.
    /// </summary>
    [Fact]
    public async Task PayOnline_AnItemPaidAfterTheGymsYes_PutsItsPartOnTheWallet()
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Plan, debtor.Order);
        await AcceptedAndUnheardAsync(id);
        await PayAtTheDeskAsync(debtor, debtor.Order.Id, 10_000m);
        Bank.Tell(authority, GatewayPaymentState.Verified);

        await ReturnAsync(debtor.Site, authority);
        await ReturnAsync(debtor.Site, authority);

        var online = (await PaymentsAsync()).Where(payment => payment.Method == PaymentMethod.Online).ToList();
        online.Select(payment => (payment.SubscriptionId, payment.CafeOrderId, payment.WalletMemberId, payment.Amount)).ShouldBe(
            [
                (debtor.Plan.Id, null, null, PlanPrice),
                (null, debtor.Order.Id, null, OrderPrice - 10_000m),
                (null, null, debtor.Member.Id, 10_000m),
            ],
            ignoreOrder: true);
        (await TestWallets.BalanceAsync(debtor.Desk, debtor.DeskToken, debtor.Member.Id)).ShouldBe(10_000m);
        (await OwedAsync(debtor)).ShouldBe([debtor.Cardio.Id, debtor.Analysis.Id], ignoreOrder: true);
        var result = await PurchaseAsync(debtor.Site, debtor.Token, id);
        result.GetProperty("amount").GetDecimal().ShouldBe(PlanPrice + OrderPrice);
        result.GetProperty("settledDebt").GetDecimal().ShouldBe(PlanPrice + OrderPrice - 10_000m);
    }

    [Fact]
    public async Task PayOnline_AllOfItCancelledAfterTheGymsYes_IsOnTheWallet()
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Order);
        await AcceptedAndUnheardAsync(id);
        await CancelOrderAsync(debtor);
        Bank.Tell(authority, GatewayPaymentState.Verified);

        await ReturnAsync(debtor.Site, authority);

        var money = (await PaymentsAsync()).ShouldHaveSingleItem();
        (money.WalletMemberId, money.Amount, money.CafeOrderId).ShouldBe((debtor.Member.Id, OrderPrice, null));
        (await RowAsync(id)).PaymentId.ShouldBe(money.Id);
        (await PurchaseAsync(debtor.Site, debtor.Token, id)).GetProperty("settledDebt").GetDecimal().ShouldBe(0m);
    }

    // ---- What is refused before the bank ----

    [Fact]
    public async Task PayOnline_WhatIsNotOwedAsRead_IsRefused()
    {
        var debtor = await DebtorAsync();
        var (_, otherSite, otherToken) = await BuyerAsync("+989121234568");

        using var otherFigure = await PayAsync(debtor, OnlinePath, debtor.Order with { Outstanding = OrderPrice - 1_000m });
        using var unknown = await PayAsync(debtor, OnlinePath, debtor.Order with { Id = Guid.CreateVersion7() });
        using var otherKind = await PayAsync(debtor, OnlinePath, debtor.Order with { Kind = "Subscription" });
        using var someoneElses = await SendAsync(otherSite, otherToken, HttpMethod.Post, OnlinePath, Body(debtor.Order));

        foreach (var refused in new[] { otherFigure, unknown, otherKind, someoneElses })
        {
            await ShouldFailAsync(refused, HttpStatusCode.Conflict, "Settlements.DebtChanged");
        }

        (await PaymentsAsync()).ShouldBeEmpty();
    }

    /// <summary>§18: فروشگاه, آنالیز and متفرقه are someone else's money.</summary>
    [Theory]
    [InlineData(OnlinePath)]
    [InlineData(FromWalletPath)]
    public async Task Pay_AnAnalysis_IsRefusedWithAllThatCameWithIt(string path)
    {
        var debtor = await DebtorAsync(balance: 2_000_000m);

        using var refused = await PayAsync(debtor, path, debtor.Order, debtor.Analysis);

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.DebtOnlyAtTheDesk");
        (await PaymentsAsync()).ShouldHaveSingleItem("only the wallet's charge is there.");
    }

    [Theory]
    [InlineData(OnlinePath)]
    [InlineData(FromWalletPath)]
    public async Task Pay_NothingOrOneItemTwice_IsRefused(string path)
    {
        var debtor = await DebtorAsync();

        using var nothing = await PayAsync(debtor, path);
        using var twice = await PayAsync(debtor, path, debtor.Order, debtor.Order);
        using var noList = await SendAsync(debtor.Site, debtor.Token, HttpMethod.Post, path, new { });
        using var emptyItem = await SendAsync(debtor.Site, debtor.Token, HttpMethod.Post, path, new { items = new object?[] { null } });

        nothing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await nothing.Content.ReadAsStringAsync(Ct)).ShouldContain("Settlements.NoItems");
        twice.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await twice.Content.ReadAsStringAsync(Ct)).ShouldContain("Settlements.DuplicateItem");
        noList.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        emptyItem.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PayOnline_WithTheGatewayClosed_IsRefusedAndTheAppIsTold()
    {
        var debtor = await DebtorAsync();
        var closed = Fixture.CreateClient(new Dictionary<string, string?> { ["OnlinePayments:Enabled"] = "false" });
        var token = await SignInAsync(closed);

        using var refused = await SendAsync(closed, token, HttpMethod.Post, OnlinePath, Body(debtor.Order));

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.DebtClosed");
        (await GetOkAsync(closed, token, DebtPath)).GetProperty("canPayOnline").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task PayOnline_LessThanTheGatewayTakes_IsRefused()
    {
        var debtor = await DebtorAsync();
        await PayAtTheDeskAsync(debtor, debtor.Order.Id, OrderPrice - 500m);

        using var refused = await PayAsync(debtor, OnlinePath, debtor.Order with { Outstanding = 500m });

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.AmountNotPayable");
    }

    /// <summary>They paid, closed the browser, still read the debt and pay again: recorded now, and not taken twice.</summary>
    [Theory]
    [InlineData(OnlinePath)]
    [InlineData(FromWalletPath)]
    public async Task Pay_AfterAnEarlierOneWasPaid_RecordsThatOneInstead(string path)
    {
        var debtor = await DebtorAsync(balance: 2_000_000m);
        var (earlier, authority) = await StartOkAsync(debtor, debtor.Order);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        using var refused = await PayAsync(debtor, path, debtor.Order);

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierDebtPaymentRecorded");
        (await RowAsync(earlier)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PaymentsAsync()).Where(payment => payment.CafeOrderId is not null).ShouldHaveSingleItem()
            .Method.ShouldBe(PaymentMethod.Online);
    }

    [Theory]
    [InlineData(OnlinePath)]
    [InlineData(FromWalletPath)]
    public async Task Pay_WhileAnEarlierOneIsBeingVerified_IsRefused(string path)
    {
        var debtor = await DebtorAsync(balance: 2_000_000m);
        var (earlier, _) = await StartOkAsync(debtor, debtor.Order);
        await AcceptedAndUnheardAsync(earlier);

        // Another item too: until the bank's word nobody knows what is still owed.
        using var refused = await PayAsync(debtor, path, debtor.Cardio);

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.EarlierDebtPaymentUnsettled");
        (await GetOkAsync(debtor.Site, debtor.Token, DebtPath)).GetProperty("isBeingVerified").GetBoolean().ShouldBeTrue();
    }

    /// <summary>Two tabs at the bank for the same order, both paid: the second one's money goes back by itself.</summary>
    [Fact]
    public async Task PayOnline_TheSameItemInTwoPayments_IsTakenOnce()
    {
        var debtor = await DebtorAsync();
        var (first, firstAuthority) = await StartOkAsync(debtor, debtor.Order);
        var (second, secondAuthority) = await StartOkAsync(debtor, debtor.Order);
        Bank.Tell(firstAuthority, GatewayPaymentState.Paid);
        Bank.Tell(secondAuthority, GatewayPaymentState.Paid);

        await Task.WhenAll(ReturnAsync(debtor.Site, firstAuthority), ReturnAsync(debtor.Site, secondAuthority));
        await ReturnAsync(debtor.Site, firstAuthority);
        await ReturnAsync(debtor.Site, secondAuthority);

        (await PaymentsAsync()).ShouldHaveSingleItem().Amount.ShouldBe(OrderPrice);
        new[] { (await RowAsync(first)).Status, (await RowAsync(second)).Status }
            .ShouldBe([OnlinePaymentStatus.Paid, OnlinePaymentStatus.NotAccepted], ignoreOrder: true);
    }

    [Fact]
    public async Task PayOnline_WhenTheGatewayCannotStart_LeavesItOwedAndTheRowFailed()
    {
        var debtor = await DebtorAsync();
        var gateway = new ScriptedPaymentGateway();
        var client = Fixture.CreateClient(
            new Dictionary<string, string?>(),
            builder => builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped<IPaymentGateway>(_ => gateway))));
        var token = await SignInAsync(client);

        using var refused = await SendAsync(client, token, HttpMethod.Post, OnlinePath, Body(debtor.Order));

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "OnlinePayments.GatewayUnavailable");
        gateway.Started.ShouldHaveSingleItem().Amount.ShouldBe(OrderPrice);
        (await PaymentsAsync()).ShouldBeEmpty();
    }

    // ---- From the wallet ----

    [Fact]
    public async Task PayFromWallet_WithEnough_PaysTheTickedItemsAtOnce()
    {
        var debtor = await DebtorAsync(balance: 1_600_000m);

        var paid = await PostOkAsync(debtor.Site, debtor.Token, FromWalletPath, Body(debtor.Plan, debtor.Order));

        paid.GetProperty("amount").GetDecimal().ShouldBe(PlanPrice + OrderPrice);
        paid.GetProperty("balanceAfter").GetDecimal().ShouldBe(40_000m);
        paid.GetProperty("remainingDebt").GetDecimal().ShouldBe(CardioPrice + AnalysisPrice);
        var spent = (await PaymentsAsync()).Where(payment => payment.Method == PaymentMethod.Wallet).ToList();
        spent.ToDictionary(payment => payment.SubscriptionId ?? payment.CafeOrderId ?? Guid.Empty, payment => payment.Amount)
            .ShouldBe(new Dictionary<Guid, decimal> { [debtor.Plan.Id] = PlanPrice, [debtor.Order.Id] = OrderPrice }, ignoreOrder: true);
        spent.ShouldAllBe(payment => payment.WalletMemberId == debtor.Member.Id && payment.ReceivedByUserId == null);
        spent.Select(payment => payment.SettlementId).Distinct().ShouldHaveSingleItem().ShouldNotBeNull();
        (await TestWallets.BalanceAsync(debtor.Desk, debtor.DeskToken, debtor.Member.Id)).ShouldBe(40_000m);
    }

    [Fact]
    public async Task PayFromWallet_WithoutEnough_PaysNothing()
    {
        var debtor = await DebtorAsync(balance: PlanPrice);

        using var refused = await PayAsync(debtor, FromWalletPath, debtor.Plan, debtor.Order);

        await ShouldFailAsync(refused, HttpStatusCode.UnprocessableEntity, "Wallet.NotEnoughBalance");
        (await TestWallets.BalanceAsync(debtor.Desk, debtor.DeskToken, debtor.Member.Id)).ShouldBe(PlanPrice);
        (await OwedAsync(debtor)).Count.ShouldBe(4);
    }

    [Fact]
    public async Task PayFromWallet_SentSixTimesAtOnce_PaysOnce()
    {
        var debtor = await DebtorAsync(balance: 1_000_000m);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => PayAsync(debtor, FromWalletPath, debtor.Order)));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            await ShouldFailAsync(refused, HttpStatusCode.Conflict, "Settlements.DebtChanged");
        }

        (await TestWallets.BalanceAsync(debtor.Desk, debtor.DeskToken, debtor.Member.Id)).ShouldBe(1_000_000m - OrderPrice);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    /// <summary>§18: the switches stop new charges, never a member's own money.</summary>
    [Fact]
    public async Task PayFromWallet_WithTheGatewayAndTheWalletOff_Pays()
    {
        var debtor = await DebtorAsync(balance: 1_000_000m);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false);
        var closed = Fixture.CreateClient(new Dictionary<string, string?> { ["OnlinePayments:Enabled"] = "false" });
        var token = await SignInAsync(closed);

        var paid = await PostOkAsync(closed, token, FromWalletPath, Body(debtor.Order));

        paid.GetProperty("balanceAfter").GetDecimal().ShouldBe(1_000_000m - OrderPrice);
    }

    [Fact]
    public async Task Pay_ThePlanInEitherWay_AsksForItsReceipt()
    {
        await ExecuteAsync("UPDATE sms_settings SET enabled = true, subscription_receipt_enabled = true");
        var receipts = (RecordingSmsJobScheduler)Fixture.Services.GetRequiredService<ISubscriptionReceiptScheduler>();
        var debtor = await DebtorAsync(balance: PlanPrice);
        var second = await SellAnotherPlanAsync(debtor);
        receipts.Clear();

        await PostOkAsync(debtor.Site, debtor.Token, FromWalletPath, Body(debtor.Plan));
        var (_, authority) = await StartOkAsync(debtor, second, debtor.Order);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(debtor.Site, authority);
        await ReturnAsync(debtor.Site, authority);

        receipts.Asked.Select(asked => asked.SubscriptionId).ShouldBe([debtor.Plan.Id, second.Id]);
    }

    // ---- In the panel ----

    [Fact]
    public async Task Histories_OfADebtPaidInTheApp_KeepWhoSoldItAndNameNobodyForTheMoney()
    {
        var debtor = await DebtorAsync(balance: OrderPrice);
        var (id, authority) = await StartOkAsync(debtor, debtor.Plan);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(debtor.Site, authority);
        await PostOkAsync(debtor.Site, debtor.Token, FromWalletPath, Body(debtor.Order));

        var sale = (await ItemsAsync(debtor, $"/api/sales?{TodayRange()}&Page=1&PageSize=10"))
            .Single(row => row.GetProperty("id").GetGuid() == debtor.Plan.Id);
        var plan = (await ItemsAsync(debtor, $"/api/members/{debtor.Member.Id}/subscriptions?Page=1&PageSize=10")).ShouldHaveSingleItem();
        var payments = await ItemsAsync(debtor, $"/api/payments?{TodayRange()}&Page=1&PageSize=10");

        // The desk sold it, whoever paid it later.
        sale.GetProperty("boughtOnline").GetBoolean().ShouldBeFalse();
        sale.GetProperty("boughtFromWallet").GetBoolean().ShouldBeFalse();
        sale.GetProperty("recordedByFullName").GetString().ShouldNotBeNullOrEmpty();
        // And yet a cancel sends the money to the card, so the profile says how much came that way.
        plan.GetProperty("paidOnline").GetDecimal().ShouldBe(PlanPrice);
        var online = payments.Single(row => row.GetProperty("method").GetString() == "Online");
        var fromWallet = payments.Single(row => row.GetProperty("method").GetString() == "Wallet");
        online.GetProperty("settlement").GetProperty("id").GetGuid().ShouldBe(id);
        foreach (var row in new[] { online, fromWallet })
        {
            row.GetProperty("receivedByFullName").ValueKind.ShouldBe(JsonValueKind.Null);
            row.GetProperty("settlement").ValueKind.ShouldBe(JsonValueKind.Object);
        }
    }

    [Fact]
    public async Task AuditLog_OfADebtPaidOnlineAndCancelled_NamesItsMember()
    {
        var debtor = await DebtorAsync();
        await PayOnlineAsync(debtor, debtor.Order);
        await CancelOrderAsync(debtor);

        foreach (var type in new[] { "OnlinePaymentItem", "OnlineRefund" })
        {
            var rows = await ItemsAsync(debtor, $"/api/audit-logs?MemberId={debtor.Member.Id}&EntityType={type}&Page=1&PageSize=10");
            rows.ShouldHaveSingleItem(type).GetProperty("memberFullName").GetString().ShouldBe("علی کریمی");
        }
    }

    /// <summary>The boxes that ask before an order or a هوازی is cancelled say what the desk must not hand back.</summary>
    [Fact]
    public async Task OrderAndCardio_PaidOnlineOrFromTheWallet_SayWhatCameByTheGateway()
    {
        var debtor = await DebtorAsync(balance: OrderPrice);
        await PayOnlineAsync(debtor, debtor.Cardio);
        await PostOkAsync(debtor.Site, debtor.Token, FromWalletPath, Body(debtor.Order));

        var visit = (await GetOkAsync(debtor.Desk, debtor.DeskToken, "/api/attendance/currently-inside")).GetProperty("items")
            .EnumerateArray().ShouldHaveSingleItem();
        var orderAlone = await GetOkAsync(debtor.Desk, debtor.DeskToken, $"/api/cafe/orders/{debtor.Order.Id}");
        var cardio = visit.GetProperty("serviceCharges").EnumerateArray()
            .Single(charge => charge.GetProperty("id").GetGuid() == debtor.Cardio.Id);

        (cardio.GetProperty("netPaid").GetDecimal(), cardio.GetProperty("paidOnline").GetDecimal()).ShouldBe((CardioPrice, CardioPrice));
        foreach (var order in new[] { visit.GetProperty("cafeOrders").EnumerateArray().ShouldHaveSingleItem(), orderAlone })
        {
            (order.GetProperty("netPaid").GetDecimal(), order.GetProperty("paidOnline").GetDecimal()).ShouldBe((OrderPrice, 0m));
        }
    }

    // ---- Giving it back ----

    /// <summary>One payment at the bank for three things, cancelled one by one: each is a transfer of its own.</summary>
    [Fact]
    public async Task Cancel_WhatWasPaidOnline_ListsEachToBeSentToTheCard()
    {
        var debtor = await DebtorAsync();
        var plan = await SellAnotherPlanAsync(debtor);
        await PayOnlineAsync(debtor, plan, debtor.Cardio, debtor.Order);

        await CancelOrderAsync(debtor);
        (await RefundsToSendAsync(debtor)).ShouldHaveSingleItem().GetProperty("source").GetString().ShouldBe("CafeOrder");
        await PostOkAsync(debtor.Desk, debtor.DeskToken, $"/api/service-charges/{debtor.Cardio.Id}/void", new { reason = "انصراف" });
        await PostOkAsync(debtor.Desk, debtor.DeskToken, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        var owed = await RefundsToSendAsync(debtor);
        owed.ToDictionary(row => row.GetProperty("source").GetString()!, row => row.GetProperty("amount").GetDecimal()).ShouldBe(
            new Dictionary<string, decimal> { ["CafeOrder"] = OrderPrice, ["ServiceCharge"] = CardioPrice, ["Subscription"] = PlanPrice },
            ignoreOrder: true);
        owed.ShouldAllBe(row => row.GetProperty("cardNumber").GetString() == FakePaymentGateway.CardNumber);
        (await PaymentsAsync()).Where(payment => payment.Kind == PaymentKind.Refund)
            .ShouldAllBe(refund => refund.Method == PaymentMethod.Online);

        // One transfer recorded leaves the other two to be made.
        var order = owed.Single(row => row.GetProperty("source").GetString() == "CafeOrder").GetProperty("onlineRefundId").GetGuid();
        using var sent = await SendAsync(
            debtor.Desk, debtor.DeskToken, HttpMethod.Post, $"/api/online-refunds/{order}/sent", new { trackingNumber = "123" });
        sent.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RefundsToSendAsync(debtor)).Select(row => row.GetProperty("source").GetString())
            .ShouldBe(["ServiceCharge", "Subscription"], ignoreOrder: true);
        var refund = (await ItemsAsync(debtor, $"/api/payments?{TodayRange()}&Page=1&PageSize=10"))
            .Single(row => row.GetProperty("kind").GetString() == "Refund" && row.GetProperty("amount").GetDecimal() == OrderPrice);
        refund.GetProperty("onlineRefund").GetProperty("trackingNumber").GetString().ShouldBe("123");
    }

    /// <summary>
    /// Corrected at the desk after the gym's yes and before the bank's last word, so one هوازی is paid online
    /// twice: 40,000, then the 20,000 it had grown by. Each goes back to the card it came from.
    /// </summary>
    [Fact]
    public async Task Cancel_ACardioPaidOnlineInTwoGoes_ListsBothToBeSentBack()
    {
        var debtor = await DebtorAsync();
        var (id, authority) = await StartOkAsync(debtor, debtor.Cardio);
        await AcceptedAndUnheardAsync(id);
        using var corrected = await SendAsync(
            debtor.Desk, debtor.DeskToken, HttpMethod.Put, $"/api/service-charges/{debtor.Cardio.Id}/amount", new { amount = CardioPrice + 20_000m });
        corrected.StatusCode.ShouldBe(HttpStatusCode.OK);
        Bank.Tell(authority, GatewayPaymentState.Verified);
        await ReturnAsync(debtor.Site, authority);
        await PayOnlineAsync(debtor, debtor.Cardio with { Outstanding = 20_000m });

        await PostOkAsync(debtor.Desk, debtor.DeskToken, $"/api/service-charges/{debtor.Cardio.Id}/void", new { reason = "انصراف" });

        (await RefundsToSendAsync(debtor)).Select(row => row.GetProperty("amount").GetDecimal())
            .ShouldBe([CardioPrice, 20_000m], ignoreOrder: true);
        (await PaymentsAsync()).Where(payment => payment.Kind == PaymentKind.Refund)
            .Select(refund => (refund.Method, refund.Amount))
            .ShouldBe([(PaymentMethod.Online, CardioPrice), (PaymentMethod.Online, 20_000m)], ignoreOrder: true);
    }

    [Fact]
    public async Task Cancel_APlanPartInCashAndTheRestOnline_GivesEachBackItsOwnWay()
    {
        var debtor = await DebtorAsync();
        var plan = await SellAnotherPlanAsync(debtor);
        await PayAtTheDeskAsync(debtor, plan.Id, 500_000m, "subscriptions");
        await PayOnlineAsync(debtor, plan with { Outstanding = 1_000_000m });

        await PostOkAsync(debtor.Desk, debtor.DeskToken, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        (await PaymentsAsync()).Where(payment => payment.Kind == PaymentKind.Refund)
            .ToDictionary(refund => refund.Method, refund => refund.Amount)
            .ShouldBe(new Dictionary<PaymentMethod, decimal> { [PaymentMethod.Cash] = 500_000m, [PaymentMethod.Online] = 1_000_000m }, ignoreOrder: true);
        (await RefundsToSendAsync(debtor)).ShouldHaveSingleItem().GetProperty("amount").GetDecimal().ShouldBe(1_000_000m);
    }

    [Fact]
    public async Task Cancel_WhatWasPaidFromTheWallet_IsOnItAgain()
    {
        var debtor = await DebtorAsync(balance: 100_000m);
        await PostOkAsync(debtor.Site, debtor.Token, FromWalletPath, Body(debtor.Order));

        await CancelOrderAsync(debtor);

        (await TestWallets.BalanceAsync(debtor.Desk, debtor.DeskToken, debtor.Member.Id)).ShouldBe(100_000m);
        (await RefundsToSendAsync(debtor)).ShouldBeEmpty();
    }

    // ---- The database's own guards ----

    [Theory]
    [InlineData("UPDATE online_payments SET purpose = 'Plan'", "ck_online_payments_purpose")]
    [InlineData("UPDATE online_payments SET purpose = 'Gift'", "ck_online_payments_purpose")]
    [InlineData("UPDATE online_payments SET session_count = 12", "ck_online_payments_purpose")]
    [InlineData("UPDATE online_payment_items SET amount = 0", "ck_online_payment_items_amount_positive")]
    [InlineData("UPDATE online_payment_items SET cafe_order_id = NULL", "ck_online_payment_items_one_target")]
    [InlineData("UPDATE online_payment_items SET subscription_id = (SELECT id FROM subscriptions LIMIT 1)", "ck_online_payment_items_one_target")]
    public async Task Database_ABrokenDebtPayment_IsRefused(string sql, string constraint)
    {
        var debtor = await DebtorAsync();
        await StartOkAsync(debtor, debtor.Order);

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(sql));

        exception.ConstraintName.ShouldBe(constraint);
    }

    // ---- Helpers ----

    /// <summary>One debt as the app sends it back: what it is, and what its member read as owed.</summary>
    private sealed record Owed(string Kind, Guid Id, decimal Outstanding);

    /// <summary>A member who owes one of each, signed in on the site, and the desk they owe it to.</summary>
    private sealed record Debtor(
        Member Member, HttpClient Site, string Token, HttpClient Desk, string DeskToken, Owed Plan, Owed Cardio, Owed Analysis, Owed Order);

    private async Task<Debtor> DebtorAsync(decimal balance = 0m)
    {
        await TestWallets.ConfigureAsync(Fixture);
        var (member, site, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();

        // Charged before anything is owed: a charge pays the open debts at once (§18 By itself).
        if (balance > 0)
        {
            await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, balance);
        }

        var plan = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        var visit = await TestLockers.CheckInOkAsync(desk, deskToken, member.Id);
        var charges = $"/api/attendance/{visit.Id}/service-charges";
        var cardio = await IdOfAsync(desk, deskToken, charges, new { kind = "Cardio", amount = CardioPrice, leaveWallet = true });
        var analysis = await IdOfAsync(desk, deskToken, charges, new { kind = "Analysis", amount = AnalysisPrice });
        var category = await IdOfAsync(desk, deskToken, "/api/cafe/categories", new { name = "نوشیدنی" });
        var product = await IdOfAsync(desk, deskToken, "/api/cafe/products", new { name = "شیک پروتئین", categoryId = category, price = OrderPrice });
        var order = await IdOfAsync(
            desk, deskToken, "/api/cafe/orders",
            new { memberId = member.Id, items = new[] { new { productId = product, quantity = 1 } }, leaveWallet = true });

        return new Debtor(
            member, site, token, desk, deskToken,
            Item("Subscription", plan, PlanPrice), Item("ServiceCharge", cardio, CardioPrice),
            Item("ServiceCharge", analysis, AnalysisPrice), Item("CafeOrder", order, OrderPrice));
    }

    /// <summary>One that waits behind the first: no session of it is used, so it may still be cancelled.</summary>
    private static async Task<Owed> SellAnotherPlanAsync(Debtor debtor) =>
        Item("Subscription", await SellAtTheDeskAsync(debtor.Desk, debtor.DeskToken, debtor.Member.Id), PlanPrice);

    private static async Task<Guid> IdOfAsync(HttpClient client, string token, string path, object body) =>
        (await PostOkAsync(client, token, path, body)).GetProperty("id").GetGuid();

    private static Owed Item(string kind, Guid id, decimal outstanding) => new(kind, id, outstanding);

    private static object Body(params Owed[] items) =>
        new { items = items.Select(item => new { kind = item.Kind, id = item.Id, outstanding = item.Outstanding }) };

    private static Task<HttpResponseMessage> PayAsync(Debtor debtor, string path, params Owed[] items) =>
        SendAsync(debtor.Site, debtor.Token, HttpMethod.Post, path, Body(items));

    /// <summary>A payment of these started, with the gateway's name for it, which only the database holds.</summary>
    private async Task<(Guid Id, string Authority)> StartOkAsync(Debtor debtor, params Owed[] items)
    {
        var started = await PostOkAsync(debtor.Site, debtor.Token, OnlinePath, Body(items));
        started.GetProperty("amount").GetDecimal().ShouldBe(items.Sum(item => item.Outstanding));
        started.GetProperty("payUrl").GetString().ShouldNotBeNullOrEmpty();
        var id = started.GetProperty("id").GetGuid();

        return (id, (await RowAsync(id)).Authority.ShouldNotBeNull());
    }

    private async Task PayOnlineAsync(Debtor debtor, params Owed[] items)
    {
        var (id, authority) = await StartOkAsync(debtor, items);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(debtor.Site, authority);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
    }

    private static Task<JsonElement> PayAtTheDeskAsync(Debtor debtor, Guid itemId, decimal amount, string kind = "cafe/orders") =>
        PostOkAsync(debtor.Desk, debtor.DeskToken, $"/api/{kind}/{itemId}/payments", new { amount, method = "Cash" });

    private static Task<JsonElement> CancelOrderAsync(Debtor debtor) =>
        PostOkAsync(debtor.Desk, debtor.DeskToken, $"/api/cafe/orders/{debtor.Order.Id}/cancel", new { reason = "اشتباه ثبت شد" });

    /// <summary>What the member still reads as owed in the app.</summary>
    private static async Task<List<Guid>> OwedAsync(Debtor debtor) =>
        [.. (await GetOkAsync(debtor.Site, debtor.Token, DebtPath)).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())];

    private static async Task<List<JsonElement>> RefundsToSendAsync(Debtor debtor) =>
        [.. (await GetOkAsync(debtor.Desk, debtor.DeskToken, "/api/reports/needs-attention")).GetProperty("refundsToSend").EnumerateArray()];

    private static async Task<List<JsonElement>> ItemsAsync(Debtor debtor, string path) =>
        [.. (await GetOkAsync(debtor.Desk, debtor.DeskToken, path)).GetProperty("items").EnumerateArray()];

    /// <summary>Today as a range, as every endpoint asks for one.</summary>
    private string TodayRange()
    {
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return $"From={today}&To={today}";
    }
}
