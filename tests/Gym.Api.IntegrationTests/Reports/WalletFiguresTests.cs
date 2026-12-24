using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Cafe;
using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.History.ListPayments;
using Gym.Application.History.PaymentTotals;
using Gym.Application.History.SalesTotals;
using Gym.Application.Notifications.SendDailySms;
using Gym.Application.Reports;
using Gym.Application.Reports.GetFinancialReport;
using Gym.Application.Reports.GetReceivables;
using Gym.Application.Reports.GetTodaySummary;
using Gym.Application.Reports.GetWalletsHeld;
using Gym.Application.ServiceCharges;
using Gym.Application.Subscriptions;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Payments;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Reports;

/// <summary>
/// A wallet's money in the Owner's figures (BUSINESS_RULES.md §18 <i>In the reports</i>, roadmap
/// 18.2): counted once, on the day it arrives, whatever is later paid from it. That nothing changes
/// while nobody uses a wallet is what the reports' and the totals' own tests prove, their expected
/// figures untouched.
/// </summary>
/// <remarks>
/// No endpoint writes a wallet row yet, so those rows are saved through the entity, as the handlers
/// of 18.3 will; everything else goes through the API.
/// </remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class WalletFiguresTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static int _phoneSuffix;

    // ---- The financial report ----

    [Fact]
    public async Task Financial_PlanPaidFromAnEarlierCharge_CountsTheMoneyOnceOnTheDayItCame()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        await SaveAsync(Charge(member.Id, 2_000_000m, PaymentMethod.Card, userId, Yesterday));
        var plan = await AssignOkAsync(owner, token, member.Id, price: 1_500_000m);
        await SaveAsync(PlanFromWallet(plan.Id, member.Id, 1_500_000m, userId));

        var report = await FinancialOkAsync(owner, token, Today().AddDays(-1), Today());
        var current = report.Current;

        // Every breakdown says 2,000,000, not the 3,500,000 of the two rows added up.
        var once = new MoneyFlowResponse(2_000_000m, 0m, 2_000_000m);
        current.Revenue.ShouldBe(once);
        Source(current, RevenueSource.WalletCharge).Money.ShouldBe(once);
        current.ByMethod.Single(row => row.Method == PaymentMethod.Card).Money.ShouldBe(once);
        current.ByMethod.Sum(row => row.Money.Net).ShouldBe(2_000_000m);
        current.ReceivedByMethod.Sum(row => row.Money.Net).ShouldBe(2_000_000m);
        current.ByStaff.ShouldHaveSingleItem().Money.ShouldBe(once);
        report.Days.Select(day => day.Revenue).ShouldBe([2_000_000m, 0m]);
        current.NetProfit.ShouldBe(2_000_000m);

        // The plan is sold and fully paid all the same, and says where its money was.
        var membership = Source(current, RevenueSource.Membership);
        membership.Money.ShouldBe(new MoneyFlowResponse(0m, 0m, 0m));
        membership.FromWallet.ShouldBe(1_500_000m);
        membership.SoldPaid.ShouldBe(1_500_000m);
        membership.SoldOwed.ShouldBe(0m);
        current.SalesPaid.ShouldBe(1_500_000m);
        current.SalesOwed.ShouldBe(0m);
    }

    [Fact]
    public async Task Financial_CafeAndCardioPaidPartlyFromTheWallet_SplitWhatCameInFromWhatCameOffIt()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        await AssignOkAsync(owner, token, member.Id, price: 900_000m);
        await SaveAsync(Charge(member.Id, 500_000m, PaymentMethod.Cash, userId));
        var visit = await TestLockers.CheckInOkAsync(owner, token, member.Id);
        var cardio = await RecordCardioOkAsync(owner, token, visit.Id, 50_000m);
        await PayOkAsync(owner, token, $"/api/service-charges/{cardio.Id}/payments", 20_000m, "Cash");
        var order = await OrderOkAsync(owner, token, member.Id, price: 80_000m);
        await PayOkAsync(owner, token, $"/api/cafe/orders/{order.Id}/payments", 10_000m, "Card");
        await SaveAsync(
            Payment.RegisterForServiceCharge(cardio.Id, 30_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value,
            Payment.RegisterForCafeOrder(order.Id, 70_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value);

        var current = (await FinancialOkAsync(owner, token, Today(), Today())).Current;

        var cardioRow = Source(current, RevenueSource.Cardio);
        cardioRow.Money.Net.ShouldBe(20_000m);
        cardioRow.FromWallet.ShouldBe(30_000m);
        cardioRow.SoldPaid.ShouldBe(50_000m);
        var cafeRow = Source(current, RevenueSource.Cafe);
        cafeRow.Money.Net.ShouldBe(10_000m);
        cafeRow.FromWallet.ShouldBe(70_000m);
        cafeRow.SoldPaid.ShouldBe(80_000m);
        // The charge and the two desk payments: what the drawer and the card reader took in.
        current.Revenue.Net.ShouldBe(530_000m);
    }

    [Fact]
    public async Task Financial_PaidReturnedAndGivenBack_OnlyTheMoneyHandedBackIsARefund()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 700_000m);
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Cash, userId),
            PlanFromWallet(plan.Id, member.Id, 700_000m, userId),
            Payment.RegisterRefundForSubscription(plan.Id, 700_000m, PaymentMethod.Wallet, null, "انصراف", userId, Now, member.Id).Value,
            Payment.RegisterWalletWithdrawal(member.Id, 400_000m, PaymentMethod.Cash, null, "درخواست عضو", userId, Now).Value);

        var current = (await FinancialOkAsync(owner, token, Today(), Today())).Current;

        // The 700,000 went off the wallet and back onto it; the 400,000 left the drawer.
        var drawer = new MoneyFlowResponse(1_000_000m, 400_000m, 600_000m);
        current.Revenue.ShouldBe(drawer);
        Source(current, RevenueSource.WalletCharge).Money.ShouldBe(drawer);
        current.ByMethod.Single(row => row.Method == PaymentMethod.Cash).Money.ShouldBe(drawer);
        Source(current, RevenueSource.Membership).Money.ShouldBe(new MoneyFlowResponse(0m, 0m, 0m));
        Source(current, RevenueSource.Membership).FromWallet.ShouldBe(0m);
    }

    [Fact]
    public async Task Financial_ReturnedToTheWalletOnALaterDay_IsBelowZeroThatDayAndMovesNoMoney()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 700_000m);
        await SaveAsync(
            Charge(member.Id, 700_000m, PaymentMethod.Cash, userId, Yesterday),
            Payment.RegisterForSubscription(plan.Id, 700_000m, PaymentMethod.Wallet, null, userId, Yesterday, member.Id).Value,
            Payment.RegisterRefundForSubscription(plan.Id, 700_000m, PaymentMethod.Wallet, null, "انصراف", userId, Now, member.Id).Value);

        var report = await FinancialOkAsync(owner, token, Today(), Today());

        Source(report.Current, RevenueSource.Membership).FromWallet.ShouldBe(-700_000m);
        report.Current.Revenue.ShouldBe(new MoneyFlowResponse(0m, 0m, 0m));
        // The day before has the charge and what was paid from it.
        Source(report.Previous, RevenueSource.Membership).FromWallet.ShouldBe(700_000m);
        report.Previous.Revenue.Net.ShouldBe(700_000m);
        (await WalletsHeldAsync(owner, token)).ShouldBe(700_000m);
    }

    [Fact]
    public async Task Financial_StaffWhoOnlyTookPaymentsFromAWallet_BroughtNothingIn()
    {
        var (owner, token, ownerId) = await SignInAsync("owner", Roles.Owner);
        var (_, _, staffId) = await SignInAsync("staff", Roles.Staff);
        var member = await AddMemberAsync("علی رضایی");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 900_000m);
        await SaveAsync(
            Charge(member.Id, 900_000m, PaymentMethod.Cash, ownerId),
            PlanFromWallet(plan.Id, member.Id, 900_000m, staffId));

        var current = (await FinancialOkAsync(owner, token, Today(), Today())).Current;

        current.ByStaff.ShouldHaveSingleItem().UserId.ShouldBe(ownerId);
    }

    // ---- The day's summary and the daily report ----

    [Fact]
    public async Task TodayAndTheDailyReport_ChargeAndAPlanPaidFromIt_CountTheChargeAlone()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 900_000m);
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            PlanFromWallet(plan.Id, member.Id, 900_000m, userId));

        var summary = await GetOkAsync<TodaySummaryResponse>(owner, token, "/api/reports/today");
        var report = await DailyReportAsync();

        summary.Received.ShouldBe(1_000_000m);
        summary.PlansSold.ShouldBe(1);
        report.Received.ShouldBe(1_000_000m);
        report.Card.ShouldBe(1_000_000m);
        report.Cash.ShouldBe(0m);
        report.PlansSold.ShouldBe(1);
    }

    // ---- The histories' totals ----

    [Fact]
    public async Task Totals_PlanFromTheWalletAndAnOldDebtInCash_AddUpToTheDrawer()
    {
        // The example the developer approved the figures on (1405/10/03).
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        await SaveAsync(Charge(member.Id, 2_000_000m, PaymentMethod.Card, userId, Yesterday));
        var debt = await OrderOkAsync(owner, token, member.Id, price: 100_000m);
        await MoveOrderAsync(debt.Id, Today().AddDays(-1));
        await PayOkAsync(owner, token, $"/api/cafe/orders/{debt.Id}/payments", 100_000m, "Cash");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 1_500_000m);
        await SaveAsync(PlanFromWallet(plan.Id, member.Id, 1_500_000m, userId));

        var sales = await SalesTotalsOkAsync(owner, token, TodayRange());
        var payments = await PaymentTotalsOkAsync(owner, token, TodayRange());

        sales.ShouldBe(new SalesTotalsResponse(
            Amount: 1_500_000m,
            NetPaid: 1_500_000m,
            Remaining: 0m,
            PriorDebtPaid: 100_000m,
            NetPaidWithPriorDebt: 100_000m,
            FromWallet: 1_500_000m));
        payments.ShouldBe(new PaymentTotalsResponse(Received: 100_000m, Refunded: 0m, Net: 100_000m, FromWallet: 1_500_000m));
        // Why «از کیف پول» is there: with it the day's sales still explain the drawer.
        (sales.NetPaid + sales.PriorDebtPaid - sales.FromWallet).ShouldBe(sales.NetPaidWithPriorDebt);
        sales.NetPaidWithPriorDebt.ShouldBe(payments.Net);
    }

    [Fact]
    public async Task SalesTotals_AWalletCharge_IsNeitherASaleNorAnOldDebtPaid()
    {
        // Decided by the developer (1405/10/03): a charge is in «دریافتی» of the dashboard and in the
        // payments' totals, and in none of the sales' figures.
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        await SaveAsync(Charge(member.Id, 1_000_000m, PaymentMethod.Cash, userId));

        (await SalesTotalsOkAsync(owner, token, TodayRange())).ShouldBe(new SalesTotalsResponse(0m, 0m, 0m, 0m, 0m, 0m));
        (await PaymentTotalsOkAsync(owner, token, TodayRange()))
            .ShouldBe(new PaymentTotalsResponse(1_000_000m, 0m, 1_000_000m, 0m));
    }

    [Fact]
    public async Task SalesTotals_OldDebtPaidFromTheWallet_IsNoMoneyOfTheDay()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        await SaveAsync(Charge(member.Id, 800_000m, PaymentMethod.Card, userId, Yesterday));
        var plan = await AssignOkAsync(owner, token, member.Id, price: 800_000m);
        await MoveSubscriptionSaleAsync(plan.Id, Yesterday);
        await SaveAsync(PlanFromWallet(plan.Id, member.Id, 800_000m, userId));

        var today = await SalesTotalsOkAsync(owner, token, TodayRange());
        var yesterday = await SalesTotalsOkAsync(owner, token, Range(Today().AddDays(-1), Today().AddDays(-1)));

        today.ShouldBe(new SalesTotalsResponse(0m, 0m, 0m, 0m, 0m, 0m));
        // The debt is paid, and on the day of the sale it says from where.
        yesterday.ShouldBe(new SalesTotalsResponse(800_000m, 800_000m, 0m, 0m, 0m, 800_000m));
    }

    [Fact]
    public async Task SalesTotals_FromWallet_FollowsTheFiltersAndLeavesACancelledSaleOut()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var ali = await AddMemberAsync("علی رضایی");
        var maryam = await AddMemberAsync("مریم کاظمی");
        var aliPlan = await AssignOkAsync(owner, token, ali.Id, price: 900_000m);
        var order = await OrderOkAsync(owner, token, ali.Id, price: 60_000m);
        var maryamPlan = await AssignOkAsync(owner, token, maryam.Id, price: 500_000m);
        await SaveAsync(
            Charge(ali.Id, 1_000_000m, PaymentMethod.Card, userId),
            Charge(maryam.Id, 500_000m, PaymentMethod.Card, userId),
            PlanFromWallet(aliPlan.Id, ali.Id, 400_000m, userId),
            Payment.RegisterForCafeOrder(order.Id, 60_000m, PaymentMethod.Wallet, null, userId, Now, ali.Id).Value,
            PlanFromWallet(maryamPlan.Id, maryam.Id, 500_000m, userId),
            Payment.RegisterRefundForSubscription(maryamPlan.Id, 500_000m, PaymentMethod.Wallet, null, "انصراف", userId, Now, maryam.Id).Value);
        await CancelPlanAsync(maryamPlan.Id);

        async Task<decimal> FromWallet(string filter) =>
            (await SalesTotalsOkAsync(owner, token, TodayRange() + filter)).FromWallet;

        (await FromWallet("")).ShouldBe(460_000m);
        (await FromWallet("&source=Subscription")).ShouldBe(400_000m);
        (await FromWallet("&source=CafeOrder")).ShouldBe(60_000m);
        (await FromWallet("&source=Cardio")).ShouldBe(0m);
        (await FromWallet($"&memberId={maryam.Id}")).ShouldBe(0m);
        (await FromWallet("&paid=Paid")).ShouldBe(60_000m);
        (await FromWallet("&paid=Unpaid")).ShouldBe(400_000m);
    }

    [Fact]
    public async Task PaymentTotals_EveryFilter_AddUpTheListsRowsWithTheWalletsApart()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 900_000m);
        await PayOkAsync(owner, token, $"/api/subscriptions/{plan.Id}/payments", 100_000m, "Card");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Cash, userId),
            PlanFromWallet(plan.Id, member.Id, 800_000m, userId),
            Payment.RegisterRefundForSubscription(plan.Id, 300_000m, PaymentMethod.Wallet, null, "انصراف", userId, Now, member.Id).Value,
            Payment.RegisterWalletWithdrawal(member.Id, 200_000m, PaymentMethod.Cash, null, "درخواست عضو", userId, Now).Value);

        (await PaymentTotalsOkAsync(owner, token, TodayRange()))
            .ShouldBe(new PaymentTotalsResponse(1_100_000m, 200_000m, 900_000m, 500_000m));
        (await PaymentTotalsOkAsync(owner, token, TodayRange() + "&method=Wallet"))
            .ShouldBe(new PaymentTotalsResponse(0m, 0m, 0m, 500_000m));
        (await PaymentTotalsOkAsync(owner, token, TodayRange() + "&source=Wallet"))
            .ShouldBe(new PaymentTotalsResponse(1_000_000m, 200_000m, 800_000m, 0m));

        foreach (var filter in new[] { "", "&method=Wallet", "&method=Cash", "&source=Subscription", "&source=Wallet", $"&memberId={member.Id}" })
        {
            var totals = await PaymentTotalsOkAsync(owner, token, TodayRange() + filter);
            var list = await GetOkAsync<PagedResponse<HistoryPaymentResponse>>(owner, token, $"/api/payments?{TodayRange()}{filter}");
            (totals.Net + totals.FromWallet).ShouldBe(
                list.Items.Sum(item => item.Kind == PaymentKind.Payment ? item.Amount : -item.Amount), filter);
        }
    }

    // ---- What is owed, each way ----

    [Fact]
    public async Task Receivables_MemberWithABalance_StillOwesTheWholeDebt()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync("علی رضایی");
        var plan = await AssignOkAsync(owner, token, member.Id, price: 900_000m);
        await SaveAsync(Charge(member.Id, 1_000_000m, PaymentMethod.Cash, userId));

        (await ReceivablesAsync(owner, token)).ShouldBe(900_000m);

        await SaveAsync(PlanFromWallet(plan.Id, member.Id, 600_000m, userId));
        (await ReceivablesAsync(owner, token)).ShouldBe(300_000m);
    }

    [Fact]
    public async Task WalletsHeld_SeveralMembers_IsEveryBalanceAddedUp()
    {
        var (owner, token, userId) = await SignInAsync("owner", Roles.Owner);
        (await WalletsHeldAsync(owner, token)).ShouldBe(0m);

        var ali = await AddMemberAsync("علی رضایی");
        var maryam = await AddMemberAsync("مریم کاظمی");
        var plan = await AssignOkAsync(owner, token, ali.Id, price: 900_000m);
        await PayOkAsync(owner, token, $"/api/subscriptions/{plan.Id}/payments", 100_000m, "Cash");
        await SaveAsync(
            // Long before any range the dashboard could be on: it is what is held now.
            Charge(ali.Id, 1_000_000m, PaymentMethod.Card, userId, Now.AddYears(-2)),
            PlanFromWallet(plan.Id, ali.Id, 700_000m, userId),
            Charge(maryam.Id, 500_000m, PaymentMethod.Cash, userId),
            Payment.RegisterWalletWithdrawal(maryam.Id, 200_000m, PaymentMethod.Cash, null, "درخواست عضو", userId, Now).Value);

        (await WalletsHeldAsync(owner, token)).ShouldBe(600_000m);
    }

    [Fact]
    public async Task WalletsHeld_Staff_Returns403()
    {
        var (staff, token, _) = await SignInAsync("staff", Roles.Staff);

        using var response = await SendAsync(staff, token, HttpMethod.Get, "/api/reports/wallets", body: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- Helpers ----

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <summary>A moment early yesterday, in the gym's time zone.</summary>
    private DateTimeOffset Yesterday => Calendar().StartOfDayUtc(Today().AddDays(-1)).AddHours(1);

    private static Payment Charge(
        Guid memberId, decimal amount, PaymentMethod method, Guid userId, DateTimeOffset? paidAt = null) =>
            Payment.RegisterWalletCharge(memberId, amount, method, null, userId, paidAt ?? Now).Value;

    private static Payment PlanFromWallet(Guid planId, Guid memberId, decimal amount, Guid userId) =>
        Payment.RegisterForSubscription(planId, amount, PaymentMethod.Wallet, null, userId, Now, memberId).Value;

    private static RevenueBySourceResponse Source(FinancialPeriodResponse period, RevenueSource source) =>
        period.BySource.Single(row => row.Source == source);

    private IGymCalendar Calendar() => Fixture.Services.GetRequiredService<IGymCalendar>();

    private DateOnly Today() => Calendar().Today();

    private string TodayRange() => Range(Today(), Today());

    private static string Range(DateOnly from, DateOnly to) => $"from={Iso(from)}&to={Iso(to)}";

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(string userName, string role)
    {
        var user = await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: userName, role: role);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync(userName, TestUsers.Password), user.Id);
    }

    private async Task<Member> AddMemberAsync(string fullName)
    {
        var member = TestMembers.Seed(fullName, $"+98916{Interlocked.Increment(ref _phoneSuffix):D7}");

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    private async Task SaveAsync(params Payment[] payments)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Payments.AddRange(payments);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<SubscriptionResponse> AssignOkAsync(HttpClient client, string token, Guid memberId, decimal price)
    {
        var plan = await TestPlans.AddAsync(Fixture, price: price);

        return await SendOkAsync<SubscriptionResponse>(
            client, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", plan.Body);
    }

    private static Task<ServiceChargeResponse> RecordCardioOkAsync(
        HttpClient client, string token, Guid attendanceId, decimal amount) =>
            SendOkAsync<ServiceChargeResponse>(
                client, token, HttpMethod.Post, $"/api/attendance/{attendanceId}/service-charges", new { kind = "Cardio", amount });

    /// <summary>A member's cafe order of one product, left on their account.</summary>
    private static async Task<CafeOrderResponse> OrderOkAsync(HttpClient client, string token, Guid memberId, decimal price)
    {
        var category = await SendOkAsync<ProductCategoryResponse>(
            client, token, HttpMethod.Post, "/api/cafe/categories", new { name = $"نوشیدنی {Guid.NewGuid():N}" });
        var product = await SendOkAsync<ProductResponse>(
            client, token, HttpMethod.Post, "/api/cafe/products", new { name = $"آب {Guid.NewGuid():N}", categoryId = category.Id, price });

        return await SendOkAsync<CafeOrderResponse>(
            client,
            token,
            HttpMethod.Post,
            "/api/cafe/orders",
            new
            {
                memberId,
                attendanceId = (Guid?)null,
                items = new[] { new { productId = product.Id, quantity = 1 } },
                payment = (object?)null,
            });
    }

    private static async Task PayOkAsync(HttpClient client, string token, string path, decimal amount, string method)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path, new { amount, method });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static Task<FinancialReportResponse> FinancialOkAsync(HttpClient client, string token, DateOnly from, DateOnly to) =>
        GetOkAsync<FinancialReportResponse>(client, token, $"/api/reports/financial?{Range(from, to)}");

    private static Task<SalesTotalsResponse> SalesTotalsOkAsync(HttpClient client, string token, string query) =>
        GetOkAsync<SalesTotalsResponse>(client, token, $"/api/sales/totals?{query}");

    private static Task<PaymentTotalsResponse> PaymentTotalsOkAsync(HttpClient client, string token, string query) =>
        GetOkAsync<PaymentTotalsResponse>(client, token, $"/api/payments/totals?{query}");

    private static async Task<decimal> ReceivablesAsync(HttpClient client, string token) =>
        (await GetOkAsync<ReceivablesResponse>(client, token, "/api/reports/receivables")).Total;

    private static async Task<decimal> WalletsHeldAsync(HttpClient client, string token) =>
        (await GetOkAsync<WalletsHeldResponse>(client, token, "/api/reports/wallets")).Total;

    private async Task<DailyReportFigures> DailyReportAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<DailyReportCandidate>()
            .FiguresAsync(Today(), TestContext.Current.CancellationToken);
    }

    private static Task<T> GetOkAsync<T>(HttpClient client, string token, string path)
        where T : class =>
            SendOkAsync<T>(client, token, HttpMethod.Get, path, body: null);

    private static async Task<T> SendOkAsync<T>(HttpClient client, string token, HttpMethod method, string path, object? body)
        where T : class
    {
        using var response = await SendAsync(client, token, method, path, body);
        response.IsSuccessStatusCode.ShouldBeTrue($"{method} {path} answered {(int)response.StatusCode}.");

        return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string token, HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Marks a plan cancelled with its money already back on the wallet: the refunder names the
    /// wallet from 18.3 on, so today's cancel endpoint cannot return it.
    /// </summary>
    private Task CancelPlanAsync(Guid subscriptionId) =>
        ExecuteAsync(
            $"UPDATE subscriptions SET cancelled_at = {Now}, cancellation_reason = {"انصراف"} WHERE id = {subscriptionId}");

    private Task MoveSubscriptionSaleAsync(Guid subscriptionId, DateTimeOffset createdAt) =>
        ExecuteAsync($"UPDATE subscriptions SET created_at = {createdAt} WHERE id = {subscriptionId}");

    private Task MoveOrderAsync(Guid orderId, DateOnly orderedOn) =>
        ExecuteAsync($"UPDATE cafe_orders SET ordered_on = {orderedOn} WHERE id = {orderId}");

    private async Task ExecuteAsync(FormattableString sql)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .ExecuteSqlAsync(sql, TestContext.Current.CancellationToken);
    }
}
