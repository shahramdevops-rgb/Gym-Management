using System.Globalization;
using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;
using Gym.Infrastructure.Persistence;

using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Npgsql;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// A member charges their own wallet through the gateway: <c>POST /api/site/me/wallet/charges</c>
/// (BUSINESS_RULES.md §18 <i>Charging it</i>, task 18.6), and what is different about giving such a
/// wallet's money back.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class ChargeWalletOnlineTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string WalletPath = "/api/site/me/wallet";
    private const string ChargesPath = $"{WalletPath}/charges";

    private string Today => Fixture.Services.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ---- Paid ----

    [Fact]
    public async Task Charge_PaidAndReturnedTwice_IsOnTheWalletOnce()
    {
        var (member, client, token) = await ChargerAsync();

        var (id, authority) = await StartChargeAsync(client, token, 500_000m);
        (await BalanceAsync(client, token)).ShouldBe(0m);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        var landed = await ReturnAsync(client, authority);
        await ReturnAsync(client, authority);

        // The result page is the plans' too: only the word in its address says what was paid for.
        landed.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}?charge=1");
        (await BalanceAsync(client, token)).ShouldBe(500_000m);
        var charge = (await PaymentsAsync()).ShouldHaveSingleItem();
        charge.WalletMemberId.ShouldBe(member.Id);
        charge.Method.ShouldBe(PaymentMethod.Online);
        charge.ReceivedByUserId.ShouldBeNull();
        charge.WalletRequestId.ShouldBe(id);
        charge.ReferenceNumber.ShouldNotBeNullOrEmpty();
        (await RowAsync(id)).PaymentId.ShouldBe(charge.Id);
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Charge_ReturnedSixTimesAtOnce_IsOnTheWalletOnce()
    {
        var (_, client, token) = await ChargerAsync();
        var (_, authority) = await StartChargeAsync(client, token, 500_000m);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ReturnAsync(client, authority)));

        (await PaymentsAsync()).ShouldHaveSingleItem();
        (await BalanceAsync(client, token)).ShouldBe(500_000m);
    }

    [Fact]
    public async Task Charge_Paid_SaysOnItsPageWhatTheWalletHoldsNow()
    {
        var (_, client, token) = await ChargerAsync();
        await PayAsync(client, token, 300_000m);
        var (id, authority) = await StartChargeAsync(client, token, 500_000m);

        var open = await PurchaseAsync(client, token, id);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);
        var paid = await PurchaseAsync(client, token, id);

        open.GetProperty("status").GetString().ShouldBe("Open");
        open.GetProperty("walletBalance").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("status").GetString().ShouldBe("Paid");
        paid.GetProperty("amount").GetDecimal().ShouldBe(500_000m);
        paid.GetProperty("walletBalance").GetDecimal().ShouldBe(800_000m);
        paid.GetProperty("sessionCount").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("durationDays").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("startDate").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>§18 <i>By itself</i>: nobody is at the desk, and what they owe is paid all the same.</summary>
    [Fact]
    public async Task Charge_PaidByAMemberWithADebt_PaysItAtOnceAndSaysSo()
    {
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var plan = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        var before = await GetOkAsync(client, token, WalletPath);
        var (id, authority) = await StartChargeAsync(client, token, 2_000_000m);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);
        await ReturnAsync(client, authority);

        before.GetProperty("payableDebt").GetDecimal().ShouldBe(1_500_000m);
        (await BalanceAsync(client, token)).ShouldBe(500_000m);
        var payments = await PaymentsAsync();
        payments.Count.ShouldBe(2);
        var charge = payments.Single(payment => payment.Method == PaymentMethod.Online);
        var paid = payments.Single(payment => payment.Method == PaymentMethod.Wallet);
        (paid.SubscriptionId, paid.Amount, paid.SettlementId, paid.ReceivedByUserId, paid.WalletMemberId)
            .ShouldBe((plan, 1_500_000m, charge.Id, null, member.Id));
        paid.PaidAt.ShouldBeGreaterThan(charge.PaidAt);

        var result = await PurchaseAsync(client, token, id);
        result.GetProperty("amount").GetDecimal().ShouldBe(2_000_000m);
        result.GetProperty("settledDebt").GetDecimal().ShouldBe(1_500_000m);
        result.GetProperty("walletBalance").GetDecimal().ShouldBe(500_000m);

        // Not a plan bought in the app: the desk sold it, and the history says who.
        var today = Today;
        var sale = (await GetOkAsync(desk, deskToken, $"/api/sales?From={today}&To={today}&Page=1&PageSize=10"))
            .GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        sale.GetProperty("boughtFromWallet").GetBoolean().ShouldBeFalse();
        sale.GetProperty("recordedByFullName").GetString().ShouldNotBeNullOrEmpty();
    }

    /// <summary>The kinds the desk sells beside a plan: with nobody at the desk, their payment has no receiver either.</summary>
    [Fact]
    public async Task Charge_PaidByAMemberWhoOwesTheCafeAndCardio_PaysBoth()
    {
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        var visit = await TestLockers.CheckInOkAsync(desk, deskToken, member.Id);
        var category = await PostOkAsync(desk, deskToken, "/api/cafe/categories", new { name = "نوشیدنی" });
        var product = await PostOkAsync(
            desk, deskToken, "/api/cafe/products",
            new { name = "شیک", categoryId = category.GetProperty("id").GetGuid(), price = 60_000m });
        var cardio = await PostOkAsync(
            desk, deskToken, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Cardio", amount = 40_000m });
        var order = await PostOkAsync(
            desk, deskToken, "/api/cafe/orders",
            new { memberId = member.Id, items = new[] { new { productId = product.GetProperty("id").GetGuid(), quantity = 1 } } });
        var (id, authority) = await StartChargeAsync(client, token, 150_000m);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);

        var paid = (await PaymentsAsync()).Where(payment => payment.Method == PaymentMethod.Wallet).ToList();
        paid.ToDictionary(payment => payment.CafeOrderId ?? payment.ServiceChargeId ?? payment.SubscriptionId!.Value, payment => payment.Amount)
            .ShouldBe(
                new Dictionary<Guid, decimal>
                {
                    [order.GetProperty("id").GetGuid()] = 60_000m,
                    [cardio.GetProperty("id").GetGuid()] = 40_000m,
                    [paid.Single(payment => payment.SubscriptionId is not null).SubscriptionId!.Value] = 50_000m,
                },
                ignoreOrder: true);
        paid.ShouldAllBe(payment => payment.ReceivedByUserId == null && payment.SettlementId != null);
        (await PurchaseAsync(client, token, id)).GetProperty("settledDebt").GetDecimal().ShouldBe(150_000m);
        (await BalanceAsync(client, token)).ShouldBe(0m);
    }

    [Fact]
    public async Task Charge_PastTheLimitOnlyByWhatADebtTakes_IsLetThrough()
    {
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, 1_550_000m);
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 10_000m);
        await TestWallets.ConfigureAsync(Fixture, maxCharge: 1_600_000m, maxBalance: 1_600_000m, isOnlineEnabled: true);

        using var tooMuch = await SendAsync(client, token, HttpMethod.Post, ChargesPath, new { amount = 1_550_001m });
        var (_, authority) = await StartChargeAsync(client, token, 1_550_000m);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        await ShouldFailAsync(tooMuch, HttpStatusCode.UnprocessableEntity, "Wallet.BalanceTooLarge");
        (await BalanceAsync(client, token)).ShouldBe(1_600_000m);
    }

    [Theory]
    [InlineData("the member was deactivated")]
    [InlineData("the wallet filled up")]
    [InlineData("the wallet was switched off")]
    public async Task Charge_PaidAfterSomethingChanged_IsStillTheMembersMoney(string change)
    {
        // The bank has their money already; to send it back would help nobody (§18).
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var (_, authority) = await StartChargeAsync(client, token, 500_000m);
        await (change switch
        {
            "the member was deactivated" => DeactivateAsync(member.Id),
            "the wallet filled up" => TestWallets.ConfigureAsync(Fixture, maxCharge: 1_000m, maxBalance: 1_000m, isOnlineEnabled: true),
            _ => TestWallets.ConfigureAsync(Fixture, isEnabled: false),
        });
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);

        (await TestWallets.BalanceAsync(desk, deskToken, member.Id)).ShouldBe(500_000m);
    }

    [Fact]
    public async Task Charge_CancelledAtTheBank_PutsNothingOnTheWallet()
    {
        var (_, client, token) = await ChargerAsync();
        var (id, authority) = await StartChargeAsync(client, token, 500_000m);
        Bank.Tell(authority, GatewayPaymentState.Failed);

        var landed = await ReturnAsync(client, authority, status: "NOK");

        landed.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}?charge=1&cancelled=1");
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
        (await PaymentsAsync()).ShouldBeEmpty();
        (await BalanceAsync(client, token)).ShouldBe(0m);
    }

    // ---- Refused before the bank ----

    [Theory]
    [InlineData("the wallet is off")]
    [InlineData("charging online is off")]
    [InlineData("the gateway is closed")]
    public async Task Charge_WhileOneOfTheThreeIsOff_IsRefused(string which)
    {
        await ChargerAsync();
        await TestWallets.ConfigureAsync(Fixture, isEnabled: which != "the wallet is off", isOnlineEnabled: which == "the gateway is closed");
        using var client = Fixture.CreateClient(new Dictionary<string, string?>
        {
            [$"{OnlinePaymentOptions.SectionName}:Enabled"] = which == "the gateway is closed" ? "false" : "true",
        });
        var token = await SignInAsync(client);

        using var response = await ChargeAsync(client, token, 500_000m);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "Wallet.OnlineClosed");
        (await GetOkAsync(client, token, WalletPath)).GetProperty("onlineCharge").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(99_999, "Wallet.ChargeTooSmall")]
    [InlineData(2_000_001, "Wallet.ChargeTooLarge")]
    [InlineData(1_500_001, "Wallet.BalanceTooLarge")]
    public async Task Charge_PastALimit_IsRefusedWithoutAskingTheBank(int amount, string code)
    {
        var (_, client, token) = await ChargerAsync();
        await TestWallets.ConfigureAsync(Fixture, minCharge: 100_000m, maxCharge: 2_000_000m, maxBalance: 4_500_000m, isOnlineEnabled: true);
        await PayAsync(client, token, 1_500_000m);
        await PayAsync(client, token, 1_500_000m);
        var started = await CountStartedAsync();

        using var response = await ChargeAsync(client, token, amount);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, code);
        (await CountStartedAsync()).ShouldBe(started);
        var range = (await GetOkAsync(client, token, WalletPath)).GetProperty("onlineCharge");
        range.GetProperty("min").GetDecimal().ShouldBe(100_000m);
        range.GetProperty("max").GetDecimal().ShouldBe(1_500_000m);
    }

    [Fact]
    public async Task Charge_AnAmountThatIsNone_IsRefusedOnTheAmount()
    {
        var (_, client, token) = await ChargerAsync();

        using var response = await ChargeAsync(client, token, 0m);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Charge_ByADeactivatedMember_IsRefused()
    {
        var (member, client, token) = await ChargerAsync();
        await DeactivateAsync(member.Id);

        using var response = await ChargeAsync(client, token, 500_000m);

        await ShouldFailAsync(response, HttpStatusCode.Forbidden, "Coaching.MemberInactive");
    }

    [Fact]
    public async Task Charge_ByASiteUser_IsRefused()
    {
        await AddSiteUserAsync();
        await TestWallets.ConfigureAsync(Fixture, isOnlineEnabled: true);
        using var client = Fixture.CreateClient();

        using var response = await ChargeAsync(client, await SignInAsync(client), 500_000m);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.MembersOnly");
    }

    [Fact]
    public async Task Charge_WithoutSigningInOrWithAStaffToken_IsRefused()
    {
        var (_, client, _) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();

        using var nobody = await client.PostAsync(ChargesPath, content: null, Ct);
        using var staff = await ChargeAsync(desk, deskToken, 500_000m);

        nobody.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        staff.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Charge_TheGatewayDoesNotOpenIt_SaysSoAndLeavesItFailed()
    {
        await ChargerAsync();
        var gateway = new ScriptedPaymentGateway();
        using var client = ClientWith(gateway);

        using var response = await ChargeAsync(client, await SignInAsync(client), 500_000m);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "OnlinePayments.GatewayUnavailable");
        (await RowAsync(gateway.Started.ShouldHaveSingleItem().OrderId)).Status.ShouldBe(OnlinePaymentStatus.Failed);
    }

    [Fact]
    public async Task Charge_StartedAtTheGateway_NamesNobody()
    {
        await ChargerAsync();
        var gateway = new ScriptedPaymentGateway();
        using var client = ClientWith(gateway);

        (await ChargeAsync(client, await SignInAsync(client), 500_000m)).Dispose();

        var asked = gateway.Started.ShouldHaveSingleItem();
        asked.Amount.ShouldBe(500_000m);
        asked.Description.ShouldBe("شارژ کیف پول، باشگاه پاسارگاد");
    }

    // ---- Beside the member's other payments ----

    [Fact]
    public async Task Charge_AfterOnePaidAndNeverCameBack_RecordsThatOneInstead()
    {
        var (_, client, token) = await ChargerAsync();
        var (_, authority) = await StartChargeAsync(client, token, 500_000m);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        using var again = await ChargeAsync(client, token, 500_000m);

        await ShouldFailAsync(again, HttpStatusCode.UnprocessableEntity, "Wallet.EarlierChargeRecorded");
        (await BalanceAsync(client, token)).ShouldBe(500_000m);

        // Asked for again on purpose, it is another charge.
        await StartChargeAsync(client, token, 500_000m);
    }

    [Fact]
    public async Task Charge_AfterOneStillBeingVerified_IsRefusedUntilThatOneIsOnTheWallet()
    {
        // The bank has that money and it is on its way: another charge would be the same wish paid twice.
        var (_, client, token) = await ChargerAsync();
        var (id, authority) = await StartChargeAsync(client, token, 500_000m);
        await AcceptedAndUnheardAsync(id);

        using var again = await ChargeAsync(client, token, 500_000m);

        await ShouldFailAsync(again, HttpStatusCode.UnprocessableEntity, "Wallet.EarlierChargeUnsettled");
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);
        await StartChargeAsync(client, token, 500_000m);
    }

    [Fact]
    public async Task Charge_StillBeingVerified_NeitherStopsAPlanNorIsAskedAboutForIt()
    {
        // It can never become a second plan, which is what §17 refuses the purchase for.
        var (_, client, token) = await ChargerAsync();
        var (id, chargeAuthority) = await StartChargeAsync(client, token, 500_000m);
        await AcceptedAndUnheardAsync(id);
        Bank.Tell(chargeAuthority, GatewayPaymentState.Paid);

        var (_, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        (await PlansAsync()).ShouldHaveSingleItem();
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Charge_WhileAPlanIsBeingPaid_IsAnotherMatter()
    {
        var (_, client, token) = await ChargerAsync();
        var (planId, planAuthority) = await StartOkAsync(client, token);
        await AcceptedAndUnheardAsync(planId);
        Bank.Tell(planAuthority, GatewayPaymentState.Paid);

        await StartChargeAsync(client, token, 500_000m);

        (await RowAsync(planId)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Offer_WithTooLittleOnTheWallet_SaysWhatMayBeChargedHere()
    {
        var (_, client, token) = await ChargerAsync();
        await TestWallets.ConfigureAsync(Fixture, minCharge: 100_000m, maxCharge: 2_000_000m, maxBalance: 5_000_000m, isOnlineEnabled: true);
        await PayAsync(client, token, 200_000m);

        var wallet = (await GetOkAsync(client, token, $"{PurchasesPath}/offer")).GetProperty("wallet");

        wallet.GetProperty("balance").GetDecimal().ShouldBe(200_000m);
        wallet.GetProperty("onlineCharge").GetProperty("min").GetDecimal().ShouldBe(100_000m);
        wallet.GetProperty("onlineCharge").GetProperty("max").GetDecimal().ShouldBe(2_000_000m);
    }

    // ---- In the panel ----

    [Fact]
    public async Task Panel_AnOnlineCharge_IsMoneyThatCameInByTheGatewayWithNobodysName()
    {
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await PayAsync(client, token, 500_000m);

        var row = (await GetOkAsync(desk, deskToken, $"/api/payments?From={Today}&To={Today}&Source=Wallet&Page=1&PageSize=10"))
            .GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        var report = await GetOkAsync(desk, deskToken, $"/api/reports/financial?from={Today}&to={Today}");

        row.GetProperty("memberId").GetGuid().ShouldBe(member.Id);
        row.GetProperty("method").GetString().ShouldBe("Online");
        row.GetProperty("source").GetString().ShouldBe("Wallet");
        row.GetProperty("receivedByFullName").ValueKind.ShouldBe(JsonValueKind.Null);

        // Counted once, as money that came in by the gateway for a wallet, and sold nothing.
        var money = report.GetProperty("current");
        Received(money.GetProperty("revenue")).ShouldBe(500_000m);
        Received(One(money, "receivedByMethod", "method", "Online")).ShouldBe(500_000m);
        Received(One(money, "bySource", "source", "WalletCharge")).ShouldBe(500_000m);
        var nobody = money.GetProperty("byStaff").EnumerateArray().ShouldHaveSingleItem();
        nobody.GetProperty("userId").ValueKind.ShouldBe(JsonValueKind.Null);
        Received(nobody).ShouldBe(500_000m);
        money.GetProperty("sales").GetDecimal().ShouldBe(0m);

        static JsonElement One(JsonElement period, string list, string name, string value) =>
            period.GetProperty(list).EnumerateArray().Single(entry => entry.GetProperty(name).GetString() == value);

        static decimal Received(JsonElement entry) =>
            (entry.TryGetProperty("money", out var flow) ? flow : entry).GetProperty("received").GetDecimal();
    }

    // ---- Giving it back (§18 "Money back") ----

    [Fact]
    public async Task Withdraw_FromAWalletChargedOnline_IsByBankTransferWithItsNumber()
    {
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await PayAsync(client, token, 500_000m);

        using var cash = await WithdrawAsync(desk, deskToken, member, 500_000m, "Cash");
        using var noNumber = await WithdrawAsync(desk, deskToken, member, 500_000m, "BankTransfer", reference: " ");
        using var transfer = await WithdrawAsync(desk, deskToken, member, 500_000m, "BankTransfer", reference: "998877");

        await ShouldFailAsync(cash, HttpStatusCode.UnprocessableEntity, "Wallet.BankTransferOnly");
        await ShouldFailAsync(noNumber, HttpStatusCode.UnprocessableEntity, "Wallet.TrackingNumberRequired");
        transfer.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await TestWallets.BalanceAsync(desk, deskToken, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task Withdraw_ADeskMistakeOnAWalletChargedOnline_GoesBackTheWayItCameAndNoFurther()
    {
        // 200,000 in cash was entered for the wrong member; the other 500,000 is a card's, at the bank.
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await PayAsync(client, token, 500_000m);
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, 200_000m, "Cash");

        using var tooMuch = await WithdrawAsync(desk, deskToken, member, 200_001m, "Cash", isDeskMistake: true);
        using var otherWay = await WithdrawAsync(desk, deskToken, member, 200_000m, "Card", isDeskMistake: true);
        using var putRight = await WithdrawAsync(desk, deskToken, member, 200_000m, "Cash", isDeskMistake: true);
        using var again = await WithdrawAsync(desk, deskToken, member, 1_000m, "Cash", isDeskMistake: true);

        await ShouldFailAsync(tooMuch, HttpStatusCode.UnprocessableEntity, "Wallet.MoreThanTheDeskTook");
        await ShouldFailAsync(otherWay, HttpStatusCode.UnprocessableEntity, "Wallet.MoreThanTheDeskTook");
        putRight.StatusCode.ShouldBe(HttpStatusCode.Created);
        await ShouldFailAsync(again, HttpStatusCode.UnprocessableEntity, "Wallet.MoreThanTheDeskTook");
        (await TestWallets.BalanceAsync(desk, deskToken, member.Id)).ShouldBe(500_000m);
    }

    [Fact]
    public async Task MemberWallet_ByHowItWasCharged_SaysWhetherOnlyATransferGivesItBack()
    {
        var (member, client, token) = await ChargerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, 200_000m, "Card");

        var before = await GetOkAsync(desk, deskToken, $"/api/members/{member.Id}/wallet");
        await PayAsync(client, token, 500_000m);
        var after = await GetOkAsync(desk, deskToken, $"/api/members/{member.Id}/wallet");

        before.GetProperty("wasChargedOnline").GetBoolean().ShouldBeFalse();
        after.GetProperty("wasChargedOnline").GetBoolean().ShouldBeTrue();
    }

    // ---- The database's own guards ----

    [Theory]
    [InlineData("session_count = 12", "ck_online_payments_plan_or_charge")]
    [InlineData("session_price = 1000", "ck_online_payments_plan_or_charge")]
    [InlineData("refund_payment_id = '0199a000-0000-7000-8000-000000000001'", "ck_online_payments_plan_or_charge")]
    public async Task Database_AChargeWithAPlansParts_IsRefused(string change, string constraint)
    {
        var (_, client, token) = await ChargerAsync();
        await PayAsync(client, token, 500_000m);

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync($"UPDATE online_payments SET {change}"));

        exception.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task Database_OnlineOnWithTheWalletOff_IsRefused() =>
        (await Should.ThrowAsync<PostgresException>(() => TestWallets.ConfigureAsync(Fixture, isEnabled: false, isOnlineEnabled: true)))
            .ConstraintName.ShouldBe("ck_wallet_settings_online_needs_on");

    // ---- Helpers ----

    /// <summary>A member signed in on the site, at a gym whose wallets are charged online.</summary>
    private async Task<(Member Member, HttpClient Client, string Token)> ChargerAsync()
    {
        await TestWallets.ConfigureAsync(Fixture, isOnlineEnabled: true);

        return await BuyerAsync();
    }

    private static Task<HttpResponseMessage> ChargeAsync(HttpClient client, string token, decimal amount) =>
        SendAsync(client, token, HttpMethod.Post, ChargesPath, new { amount });

    private async Task<(Guid Id, string Authority)> StartChargeAsync(HttpClient client, string token, decimal amount)
    {
        using var response = await ChargeAsync(client, token, amount);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var id = (await response.ReadJsonAsync()).GetProperty("id").GetGuid();

        return (id, (await RowAsync(id)).Authority.ShouldNotBeNull());
    }

    private async Task PayAsync(HttpClient client, string token, decimal amount)
    {
        var (_, authority) = await StartChargeAsync(client, token, amount);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);
    }

    private static async Task<decimal> BalanceAsync(HttpClient client, string token) =>
        (await GetOkAsync(client, token, WalletPath)).GetProperty("balance").GetDecimal();

    private async Task<int> CountStartedAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OnlinePayments.CountAsync(Ct);
    }

    private HttpClient ClientWith(ScriptedPaymentGateway gateway) => Fixture.CreateClient(
        new Dictionary<string, string?>(),
        builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Scoped<IPaymentGateway>(_ => gateway))));

    private static Task<HttpResponseMessage> WithdrawAsync(
        HttpClient desk, string token, Member member, decimal amount, string method, string? reference = null, bool isDeskMistake = false) =>
        SendAsync(desk, token, HttpMethod.Post, $"/api/members/{member.Id}/wallet/withdrawals",
            new { amount, method, referenceNumber = reference, reason = "درخواست عضو", requestId = Guid.CreateVersion7(), isDeskMistake });
}
