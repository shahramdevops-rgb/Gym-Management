using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances;
using Gym.Application.Cafe;
using Gym.Application.Common.Paging;
using Gym.Application.History.ListPayments;
using Gym.Application.Members.GetMemberDebt;
using Gym.Application.Common.Sms;
using Gym.Application.ServiceCharges;
using Gym.Application.Subscriptions;
using Gym.Application.Wallets.GetMemberWallet;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// What a wallet pays without anyone asking it to (BUSINESS_RULES.md §18 <i>By itself</i>, roadmap
/// 18.8): what the desk records for the member, and, as it is charged, what they already owed. Paying
/// from it by hand is <see cref="WalletSpendingEndpointTests"/>.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class AutomaticWalletTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const decimal PlanPrice = 900_000m;
    private const decimal VisitPrice = 120_000m;

    private static int _suffix;

    // ---- A plan at the desk ----

    [Theory]
    [InlineData(1_000_000, 900_000)]
    [InlineData(900_000, 900_000)]
    [InlineData(300_000, 300_000)]
    [InlineData(0, 0)]
    public async Task SellPlan_WithABalance_TakesWhatTheWalletHoldsAndLeavesTheRestOwed(int balance, int taken)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance);

        var plan = await SellPlanAsync(client, token, member.Id);

        (plan.NetPaid, plan.PaymentStatus).ShouldBe((taken, taken == PlanPrice ? PaymentStatus.Paid
            : taken > 0 ? PaymentStatus.Partial
            : PaymentStatus.Unpaid));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(balance - taken);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(PlanPrice - taken);
    }

    [Fact]
    public async Task SellPlan_WithADiscountCode_TakesOnlyWhatIsLeftOffTheWallet()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 1_000_000m);
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);
        await TestDiscounts.AddAsync(Fixture);

        var sold = await PostAsync<SubscriptionResponse>(
            client, token, $"/api/members/{member.Id}/subscriptions", new { sessionCount = plan.SessionCount, discountCode = "YALDA" });

        (sold.Price, sold.DiscountAmount, sold.NetPaid).ShouldBe((720_000m, 180_000m, 720_000m));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(280_000m);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(0m);
    }

    [Fact]
    public async Task SellPlan_PaidByTheWallet_IsAnOrdinaryPaymentTheSellerTook()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: PlanPrice);

        var plan = await SellPlanAsync(client, token, member.Id);

        var paid = (await PaymentsAsync()).Single(payment => payment.Method == PaymentMethod.Wallet);
        (paid.Kind, paid.SubscriptionId, paid.WalletMemberId, paid.Amount, paid.SettlementId, paid.WalletRequestId)
            .ShouldBe((PaymentKind.Payment, plan.Id, member.Id, PlanPrice, null, null));
        paid.ReceivedByUserId.ShouldNotBeNull();
    }

    [Fact]
    public async Task SellPlan_LeavingTheWalletAlone_IsADebtAndKeepsTheBalance()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 1_000_000m);
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);

        var sold = await PostAsync<SubscriptionResponse>(
            client, token, $"/api/members/{member.Id}/subscriptions", plan.BodyLeavingWallet);

        sold.NetPaid.ShouldBe(0m);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(1_000_000m);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(PlanPrice);
    }

    [Fact]
    public async Task SellPlan_WithAnOlderDebt_PaysOnlyTheOneBeingSold()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 1_000_000m);
        var order = await OrderAsync(client, token, member.Id, 60_000m, leaveWallet: true);

        await SellPlanAsync(client, token, member.Id);

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
        (await DebtAsync(client, token, member.Id)).Items.ShouldHaveSingleItem().Id.ShouldBe(order.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RenewPlan_WithABalance_TakesItOffUnlessTheDeskSaysNot(bool leaveWallet)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 2_000_000m);
        await SellPlanAsync(client, token, member.Id);

        var renewed = await PostAsync<SubscriptionResponse>(
            client, token, $"/api/members/{member.Id}/subscriptions/renew", leaveWallet ? new { leaveWallet } : null);

        renewed.NetPaid.ShouldBe(leaveWallet ? 0m : PlanPrice);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(leaveWallet ? 1_100_000m : 200_000m);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SellSingleVisit_WithABalance_TakesItOffUnlessTheDeskSaysNot(bool leaveWallet)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 200_000m);
        await TestPlans.SetPricesAsync(Fixture, singleVisitPrice: VisitPrice);

        var visit = await PostAsync<SubscriptionResponse>(
            client, token, $"/api/members/{member.Id}/subscriptions/single-visit", leaveWallet ? new { leaveWallet } : null);

        visit.NetPaid.ShouldBe(leaveWallet ? 0m : VisitPrice);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(leaveWallet ? 200_000m : 80_000m);
    }

    /// <summary>The switches stop charging only; what is on a wallet stays its member's money.</summary>
    [Fact]
    public async Task SellPlan_WalletSwitchedOff_StillTakesWhatIsOnIt()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 1_000_000m);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false);

        var plan = await SellPlanAsync(client, token, member.Id);

        plan.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    /// <summary>A plan the wallet pays whole earns its receipt SMS; one it pays in part is still a debt (§10).</summary>
    [Theory]
    [InlineData(1_000_000, true)]
    [InlineData(300_000, false)]
    public async Task SellPlan_AsksForTheReceiptOnlyWhenTheWalletPaidItWhole(int balance, bool asked)
    {
        await TurnReceiptsOnAsync();
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance);
        var receipts = Receipts();

        var plan = await SellPlanAsync(client, token, member.Id);

        receipts.Asked.Select(ask => ask.SubscriptionId).ShouldBe(asked ? [plan.Id] : []);
    }

    [Fact]
    public async Task CancelPlan_TheWalletPaid_ReturnsTheMoneyAndSettlesNothingWithIt()
    {
        // What a cancel returns is not a charge: an older debt stays as it is (§18).
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: PlanPrice);
        var plan = await SellPlanAsync(client, token, member.Id);
        await OrderAsync(client, token, member.Id, 60_000m);

        await PostAsync<object>(client, token, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(PlanPrice);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(60_000m);
    }

    // ---- Sold with the check-in ----

    [Theory]
    [InlineData("SingleVisit", 200_000, 120_000)]
    [InlineData("SingleVisit", 50_000, 50_000)]
    [InlineData("Membership", 1_000_000, 900_000)]
    public async Task CheckInWithASale_WithABalance_TakesItOffAndTellsTheDesk(string kind, int balance, int taken)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance);
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);
        await TestPlans.SetPricesAsync(Fixture, singleVisitPrice: VisitPrice);

        var visit = await CheckInWithSaleAsync(
            client, token, member.Id, new { kind, sessionCount = kind == "Membership" ? plan.SessionCount : (int?)null });

        visit.PaidFromWallet.ShouldBe(taken);
        visit.MemberDebt.ShouldBe((kind == "Membership" ? PlanPrice : VisitPrice) - taken);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(balance - taken);
    }

    [Fact]
    public async Task CheckInWithASale_LeavingTheWalletAlone_TakesNothing()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 200_000m);
        await TestPlans.SetPricesAsync(Fixture, singleVisitPrice: VisitPrice);

        var visit = await CheckInWithSaleAsync(client, token, member.Id, new { kind = "SingleVisit", leaveWallet = true });

        (visit.PaidFromWallet, visit.MemberDebt).ShouldBe((0m, VisitPrice));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(200_000m);
    }

    [Fact]
    public async Task CheckInWithASale_OnATakenLocker_TakesNothingOffTheWallet()
    {
        // The sale and its money are undone with the visit that could not be written.
        var (client, token) = await SignInAsync();
        var inside = await AddMemberAsync(client, token, balance: 0m);
        var member = await AddMemberAsync(client, token, balance: 1_000_000m);
        await TestPlans.SetPricesAsync(Fixture, singleVisitPrice: VisitPrice);
        await CheckInWithSaleAsync(client, token, inside.Id, new { kind = "SingleVisit" }, locker: 7);

        using var refused = await SendAsync(
            client, token, HttpMethod.Post, $"/api/members/{member.Id}/attendance/check-in",
            new { lockerId = TestLockers.IdOf(7), sale = new { kind = "SingleVisit" } });

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(1_000_000m);
    }

    [Fact]
    public async Task CheckInWithASale_ThePlanPaidWhole_AsksForItsReceipt()
    {
        await TurnReceiptsOnAsync();
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: PlanPrice);
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);
        var receipts = Receipts();

        var visit = await CheckInWithSaleAsync(
            client, token, member.Id, new { kind = "Membership", sessionCount = plan.SessionCount });

        receipts.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(visit.SubscriptionId!.Value);
    }

    // ---- هوازی, and what a wallet never pays for ----

    [Theory]
    [InlineData(100_000, false, 40_000)]
    [InlineData(30_000, false, 30_000)]
    [InlineData(100_000, true, 0)]
    public async Task RecordCardio_WithABalance_TakesItOffUnlessTheDeskSaysNot(int balance, bool leaveWallet, int taken)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance);
        var visit = await CheckInAsync(client, token, member.Id);

        var cardio = await PostAsync<ServiceChargeResponse>(
            client, token, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Cardio", amount = 40_000m, leaveWallet });

        cardio.NetPaid.ShouldBe(taken);
        // Money moved on it, so its amount is corrected by a void, as for any paid charge (§7).
        cardio.CanChangeAmount.ShouldBe(taken == 0);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(balance - taken);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(40_000m - taken);
    }

    [Fact]
    public async Task RecordCardio_VoidedAndEnteredAgain_TakesOnlyTheRightAmount()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 100_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        var path = $"/api/attendance/{visit.Id}/service-charges";
        var wrong = await PostAsync<ServiceChargeResponse>(client, token, path, new { kind = "Cardio", amount = 90_000m });

        await PostAsync<object>(client, token, $"/api/service-charges/{wrong.Id}/void", new { reason = "مبلغ اشتباه" });
        await PostAsync<ServiceChargeResponse>(client, token, path, new { kind = "Cardio", amount = 40_000m });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(60_000m);
    }

    [Theory]
    [InlineData("Analysis")]
    [InlineData("Other")]
    [InlineData("Miscellaneous")]
    public async Task RecordSale_WithABalance_LeavesTheWalletAlone(string kind)
    {
        // That money is someone else's (§12), so the wallet pays none of it, asked or not.
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 100_000m);
        var visit = await CheckInAsync(client, token, member.Id);

        if (kind == "Miscellaneous")
        {
            await PostAsync<List<ServiceChargeResponse>>(
                client, token, $"/api/attendance/{visit.Id}/service-charges/shop",
                new { items = new[] { new { description = "دستکش", quantity = 1, unitPrice = 40_000m } } });
        }
        else
        {
            await PostAsync<ServiceChargeResponse>(
                client, token, $"/api/attendance/{visit.Id}/service-charges", new { kind, amount = 40_000m });
        }

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(40_000m);
    }

    [Fact]
    public async Task RecordCardio_ForAGuest_IsLeftForTheirSettlement()
    {
        var (client, token) = await SignInAsync();
        var guest = await TestGuests.CheckInOkAsync(client, token);

        var cardio = await PostAsync<ServiceChargeResponse>(
            client, token, $"/api/attendance/{guest.Id}/service-charges", new { kind = "Cardio", amount = 40_000m });

        cardio.NetPaid.ShouldBe(0m);
    }

    // ---- The cafe ----

    [Theory]
    [InlineData(100_000, null, 60_000)]
    [InlineData(50_000, null, 50_000)]
    [InlineData(50_000, 10_000, 50_000)]
    [InlineData(100_000, 20_000, 40_000)]
    [InlineData(100_000, 60_000, 0)]
    public async Task Order_OfAMember_TakesOffTheWalletWhatTheTillWasNotHanded(int balance, int? cash, int taken)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance);

        var order = await OrderAsync(
            client, token, member.Id, 60_000m, payment: cash is { } amount ? new { amount, method = "Cash" } : null);

        order.NetPaid.ShouldBe(taken + (cash ?? 0));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(balance - taken);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(60_000m - order.NetPaid);
    }

    [Fact]
    public async Task Order_LeavingTheWalletAlone_GoesOnTheAccount()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 100_000m);

        var order = await OrderAsync(client, token, member.Id, 60_000m, leaveWallet: true);

        order.NetPaid.ShouldBe(0m);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    /// <summary>
    /// The answer to an order was lost and the desk presses again. By now the wallet has paid part of it,
    /// which the request says nothing of: it is still the same order, not another one.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(10_000)]
    public async Task Order_SentAgainAfterALostAnswer_IsTheSameOrder(int? cash)
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 50_000m);
        var product = await AddProductAsync(client, token, 60_000m);
        var request = new
        {
            memberId = member.Id,
            items = new[] { new { productId = product, quantity = 1 } },
            payment = cash is { } amount ? new { amount, method = "Cash" } : null,
            requestId = Guid.CreateVersion7(),
        };

        await PostAsync<CafeOrderResponse>(client, token, "/api/cafe/orders", request);
        using var second = await SendAsync(client, token, HttpMethod.Post, "/api/cafe/orders", request);

        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEntered");
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task Order_SentAgainNowLeavingTheWalletAlone_SaysTheFirstWasOtherwise()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 100_000m);
        var product = await AddProductAsync(client, token, 60_000m);
        var requestId = Guid.CreateVersion7();
        object Request(bool leaveWallet) => new
        {
            memberId = member.Id,
            items = new[] { new { productId = product, quantity = 1 } },
            requestId,
            leaveWallet,
        };

        await PostAsync<CafeOrderResponse>(client, token, "/api/cafe/orders", Request(leaveWallet: false));
        using var second = await SendAsync(client, token, HttpMethod.Post, "/api/cafe/orders", Request(leaveWallet: true));

        (await second.ReadErrorCodeAsync()).ShouldBe("CafeOrders.AlreadyEnteredDifferently");
    }

    /// <summary>Two things recorded at the same moment, on a wallet that holds enough for one of them.</summary>
    [Fact]
    public async Task Record_SeveralAtOnce_NeverTakesMoreThanTheBalance()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 100_000m);
        var product = await AddProductAsync(client, token, 60_000m);

        var orders = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PostAsync<CafeOrderResponse>(
            client, token, "/api/cafe/orders",
            new { memberId = member.Id, items = new[] { new { productId = product, quantity = 1 } } })));

        orders.Sum(order => order.NetPaid).ShouldBe(100_000m);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(0m);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(200_000m);
    }

    /// <summary>Each kind of sale takes the member's lock before it reads the balance, or two of them would spend it.</summary>
    [Fact]
    public async Task Record_OneOfEachKindAtOnce_NeverTakesMoreThanTheBalance()
    {
        var (client, token) = await SignInAsync();

        for (var round = 0; round < 5; round++)
        {
            var member = await AddMemberAsync(client, token, balance: 0m);
            var visit = await CheckInAsync(client, token, member.Id);
            await TestWallets.ChargeOkAsync(client, token, member.Id, 100_000m);

            await Task.WhenAll(
                SellPlanAsync(client, token, member.Id),
                PostAsync<ServiceChargeResponse>(
                    client, token, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Cardio", amount = 80_000m }),
                OrderAsync(client, token, member.Id, 60_000m));

            (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(0m);
            (await DebtAsync(client, token, member.Id)).Total.ShouldBe(PlanPrice + 80_000m + 60_000m - 100_000m);
        }
    }

    /// <summary>The desk takes cash for a debt while another desk charges the wallet, which pays the same debt.</summary>
    [Fact]
    public async Task Charge_WhileTheDebtIsPaidInCash_PaysItOnceOnly()
    {
        var (client, token) = await SignInAsync();

        for (var round = 0; round < 5; round++)
        {
            var member = await AddMemberAsync(client, token, balance: 0m);
            var plan = await SellPlanAsync(client, token, member.Id);

            var cash = SendAsync(
                client, token, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/payments",
                new { amount = PlanPrice, method = "Cash", referenceNumber = (string?)null });
            var charge = TestWallets.ChargeOkAsync(client, token, member.Id, PlanPrice);
            using var paid = await cash;
            var settled = (await charge).SettledDebt;

            // Whoever came second found nothing owed.
            (paid.StatusCode, settled).ShouldBeOneOf((HttpStatusCode.Created, 0m), (HttpStatusCode.UnprocessableEntity, PlanPrice));
            if (settled > 0)
            {
                (await paid.ReadErrorCodeAsync()).ShouldBe("Payments.Overpayment");
            }

            (await DebtAsync(client, token, member.Id)).Total.ShouldBe(0m);
            (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(PlanPrice - settled);
        }
    }

    // ---- A charge pays what is owed ----

    [Fact]
    public async Task Charge_MemberWithDebts_PaysThemInTheOrderOfASettlement()
    {
        // The cafe first, then هوازی, then the plan (§5); the آنالیز is not the gym's money and stays.
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);
        var (plan, cardio, analysis, order) = await OweOneOfEachAsync(client, token, member.Id);

        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);

        (charge.Amount, charge.SettledDebt, charge.Balance).ShouldBe((500_000m, 500_000m, 0m));
        (await DebtAsync(client, token, member.Id)).Items.ToDictionary(item => item.Id, item => item.Outstanding).ShouldBe(
            new Dictionary<Guid, decimal> { [plan] = PlanPrice - 400_000m, [analysis] = 200_000m }, ignoreOrder: true);

        var settled = (await PaymentsAsync()).Where(payment => payment.Method == PaymentMethod.Wallet).ToList();
        settled.ToDictionary(payment => payment.SubscriptionId ?? payment.CafeOrderId ?? payment.ServiceChargeId!.Value, payment => payment.Amount)
            .ShouldBe(new Dictionary<Guid, decimal> { [order] = 60_000m, [cardio] = 40_000m, [plan] = 400_000m }, ignoreOrder: true);
        settled.ShouldAllBe(payment => payment.SettlementId == charge.PaymentId && payment.WalletMemberId == member.Id);
        settled.ShouldAllBe(payment => payment.ReceivedByUserId != null);
    }

    [Fact]
    public async Task Charge_MoreThanTheDebt_LeavesTheRestOnTheWallet()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);
        await SellPlanAsync(client, token, member.Id);
        (await WalletAsync(client, token, member.Id)).PayableDebt.ShouldBe(PlanPrice);

        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 2_000_000m);

        (charge.SettledDebt, charge.Balance).ShouldBe((PlanPrice, 1_100_000m));
        var wallet = await WalletAsync(client, token, member.Id);
        (wallet.Balance, wallet.PayableDebt).ShouldBe((1_100_000m, 0m));
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(0m);
    }

    [Fact]
    public async Task Charge_MemberWithoutADebt_SettlesNothing()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);

        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);

        (charge.SettledDebt, charge.Balance).ShouldBe((0m, 500_000m));
        (await PaymentsAsync()).ShouldHaveSingleItem();
    }

    /// <summary>What the charge pays at once does not stay on the wallet, so «سقف موجودی» does not count it.</summary>
    [Fact]
    public async Task Charge_PastTheMostAWalletMayHold_IsRefusedOnlyForWhatWouldStayOnIt()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 200_000m);
        await OrderAsync(client, token, member.Id, 100_000m, leaveWallet: true);
        await TestWallets.ConfigureAsync(Fixture, maxCharge: 500_000m, maxBalance: 500_000m);

        using var tooMuch = await TestWallets.ChargeAsync(client, token, member.Id, 400_001m);
        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 400_000m);

        (await tooMuch.ReadErrorCodeAsync()).ShouldBe("Wallet.BalanceTooLarge");
        (charge.SettledDebt, charge.Balance).ShouldBe((100_000m, 500_000m));
    }

    [Fact]
    public async Task Charge_SentTwice_PaysTheDebtOnce()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);
        await SellPlanAsync(client, token, member.Id);
        var requestId = Guid.CreateVersion7();

        using var first = await TestWallets.ChargeAsync(client, token, member.Id, 1_000_000m, requestId: requestId);
        using var second = await TestWallets.ChargeAsync(client, token, member.Id, 1_000_000m, requestId: requestId);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsSuccessStatusCode.ShouldBeFalse();
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
        (await PaymentsAsync()).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Charge_ThatPaidAPlanOff_AsksForItsReceipt()
    {
        await TurnReceiptsOnAsync();
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);
        var plan = await SellPlanAsync(client, token, member.Id);
        var receipts = Receipts();

        await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);
        receipts.Asked.ShouldBeEmpty("the plan is still half owed.");
        await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);

        receipts.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(plan.Id);
    }

    [Fact]
    public async Task History_OfAChargeThatPaidDebts_ShowsTheChargeAndOneSettlement()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);
        await OrderAsync(client, token, member.Id, 60_000m);
        await SellPlanAsync(client, token, member.Id);
        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 1_000_000m);

        using var response = await SendAsync(client, token, HttpMethod.Get, $"/api/payments?memberId={member.Id}");
        var rows = (await response.Content.ReadFromJsonAsync<PagedResponse<HistoryPaymentResponse>>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Items;

        rows.Count.ShouldBe(3);
        rows.Single(row => row.Id == charge.PaymentId).Settlement.ShouldBeNull();
        // Newest first: what the charge paid stands after it in time, so before it in the list.
        rows[^1].Id.ShouldBe(charge.PaymentId);
        rows.Take(2).ShouldAllBe(row => row.Settlement != null && row.Settlement.Id == charge.PaymentId && row.Method == PaymentMethod.Wallet);
    }

    [Fact]
    public async Task CancelItem_ThatAChargePaidOff_ReturnsTheMoneyToTheWallet()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 0m);
        var plan = await SellPlanAsync(client, token, member.Id);
        await TestWallets.ChargeOkAsync(client, token, member.Id, 1_000_000m);

        await PostAsync<object>(client, token, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(1_000_000m);
    }

    /// <summary>
    /// Nobody at the desk is named only on what a member paid by themselves: a debt their online charge
    /// paid is one, a هوازی the desk recorded is not.
    /// </summary>
    [Fact]
    public async Task Database_WalletPaymentWithoutAReceiver_IsOnlyOneOfASettlement()
    {
        var (client, token) = await SignInAsync();
        var member = await AddMemberAsync(client, token, balance: 100_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        await PostAsync<ServiceChargeResponse>(
            client, token, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Cardio", amount = 40_000m });
        const string NameNobody = "UPDATE payments SET received_by_user_id = NULL";
        const string OfTheCardio = "WHERE service_charge_id IS NOT NULL";

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync($"{NameNobody} {OfTheCardio}"));

        exception.ConstraintName.ShouldBe("ck_payments_received_by");
        await ExecuteAsync($"{NameNobody}, settlement_id = gen_random_uuid() {OfTheCardio}");
        (await PaymentsAsync()).Count(payment => payment.ReceivedByUserId is null).ShouldBe(1);
    }

    // ---- Helpers ----

    private async Task<(HttpClient Client, string Token)> SignInAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "desk", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("desk", TestUsers.Password));
    }

    private async Task<Member> AddMemberAsync(HttpClient client, string token, decimal balance)
    {
        await TestWallets.ConfigureAsync(Fixture);
        var suffix = Interlocked.Increment(ref _suffix);
        var member = TestMembers.Seed($"عضو {suffix}", $"+98915{suffix:D7}");
        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Members.Add(member);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        if (balance > 0)
        {
            await TestWallets.ChargeOkAsync(client, token, member.Id, balance);
        }

        return member;
    }

    /// <summary>A plan of ten sessions for <see cref="PlanPrice"/>, sold as the profile sells one.</summary>
    private async Task<SubscriptionResponse> SellPlanAsync(HttpClient client, string token, Guid memberId)
    {
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);

        return await PostAsync<SubscriptionResponse>(client, token, $"/api/members/{memberId}/subscriptions", plan.Body);
    }

    /// <summary>A plan, a هوازی of 40,000, an آنالیز of 200,000 and an order of 60,000, none of them paid.</summary>
    private async Task<(Guid Plan, Guid Cardio, Guid Analysis, Guid Order)> OweOneOfEachAsync(
        HttpClient client, string token, Guid memberId)
    {
        var plan = await SellPlanAsync(client, token, memberId);
        var visit = await TestLockers.CheckInOkAsync(client, token, memberId);
        var path = $"/api/attendance/{visit.Id}/service-charges";
        var cardio = await PostAsync<ServiceChargeResponse>(client, token, path, new { kind = "Cardio", amount = 40_000m });
        var analysis = await PostAsync<ServiceChargeResponse>(client, token, path, new { kind = "Analysis", amount = 200_000m });
        var order = await OrderAsync(client, token, memberId, 60_000m);

        return (plan.Id, cardio.Id, analysis.Id, order.Id);
    }

    /// <summary>A visit on a plan paid in cash, so neither the wallet nor the debt knows of it.</summary>
    private async Task<AttendanceResponse> CheckInAsync(HttpClient client, string token, Guid memberId)
    {
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);
        var sold = await PostAsync<SubscriptionResponse>(
            client, token, $"/api/members/{memberId}/subscriptions", plan.BodyLeavingWallet);
        await PostAsync<object>(
            client, token, $"/api/subscriptions/{sold.Id}/payments", new { amount = PlanPrice, method = "Cash" });

        return await TestLockers.CheckInOkAsync(client, token, memberId);
    }

    private static Task<AttendanceResponse> CheckInWithSaleAsync(
        HttpClient client, string token, Guid memberId, object sale, int locker = 1) =>
            PostAsync<AttendanceResponse>(
                client, token, $"/api/members/{memberId}/attendance/check-in", new { lockerId = TestLockers.IdOf(locker), sale });

    private static async Task<Guid> AddProductAsync(HttpClient client, string token, decimal price)
    {
        var suffix = Interlocked.Increment(ref _suffix);
        var category = await PostAsync<ProductCategoryResponse>(
            client, token, "/api/cafe/categories", new { name = $"نوشیدنی {suffix}" });
        var product = await PostAsync<ProductResponse>(
            client, token, "/api/cafe/products", new { name = $"آب {suffix}", categoryId = category.Id, price });

        return product.Id;
    }

    private static async Task<CafeOrderResponse> OrderAsync(
        HttpClient client, string token, Guid memberId, decimal price, object? payment = null, bool leaveWallet = false)
    {
        var productId = await AddProductAsync(client, token, price);

        return await PostAsync<CafeOrderResponse>(client, token, "/api/cafe/orders",
            new { memberId, items = new[] { new { productId, quantity = 1 } }, payment, leaveWallet });
    }

    private static async Task<MemberDebtResponse> DebtAsync(HttpClient client, string token, Guid memberId) =>
        await ReadAsync<MemberDebtResponse>(await SendAsync(client, token, HttpMethod.Get, $"/api/members/{memberId}/debt"), "debt");

    private static async Task<MemberWalletResponse> WalletAsync(HttpClient client, string token, Guid memberId) =>
        await ReadAsync<MemberWalletResponse>(await SendAsync(client, token, HttpMethod.Get, $"/api/members/{memberId}/wallet"), "wallet");

    private async Task<List<Payment>> PaymentsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The receipt SMS is asked for only while the Owner has it on (§10).</summary>
    private Task TurnReceiptsOnAsync() =>
        ExecuteAsync("UPDATE sms_settings SET enabled = true, subscription_receipt_enabled = true");

    private async Task ExecuteAsync(string sql)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }

    private RecordingSubscriptionReceiptScheduler Receipts()
    {
        var receipts = Fixture.Services.GetRequiredService<ISubscriptionReceiptScheduler>()
            .ShouldBeOfType<RecordingSubscriptionReceiptScheduler>();
        receipts.Clear();

        return receipts;
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string token, string path, object? body)
        where T : class =>
            await ReadAsync<T>(await SendAsync(client, token, HttpMethod.Post, path, body), path);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, string path)
        where T : class
    {
        using (response)
        {
            response.IsSuccessStatusCode.ShouldBeTrue(
                $"{path} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");

            return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
        }
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string token, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }
}
