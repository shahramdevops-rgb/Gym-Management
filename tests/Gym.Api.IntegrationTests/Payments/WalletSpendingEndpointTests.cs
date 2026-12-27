using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances;
using Gym.Application.Cafe;
using Gym.Application.Members.GetMemberDebt;
using Gym.Application.Payments;
using Gym.Application.Payments.SettleMemberDebt;
using Gym.Application.ServiceCharges;
using Gym.Application.Subscriptions;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// Paying from a wallet and getting the money back on it (BUSINESS_RULES.md §18 <i>Paying from it</i>
/// and <i>Money back</i>, roadmap 18.3): every way the desk pays, every way it cancels, and several of
/// them at one moment. The helpers record each item with the wallet left alone, so there is something
/// to pay by hand; what comes off it by itself is <see cref="AutomaticWalletTests"/>.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class WalletSpendingEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const decimal PlanPrice = 900_000m;

    private static int _suffix;

    // ---- One item ----

    [Fact]
    public async Task Pay_PlanPartlyFromTheWallet_TakesItOffAndLeavesTheRestOwed()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 1_000_000m);
        var plan = await SellPlanAsync(client, token, member.Id);

        using var response = await PayPlanAsync(client, token, plan.Id, 400_000m);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var paid = await ReadAsync<PaymentResponse>(response);
        (paid.TargetNetPaid, paid.TargetPaymentStatus).ShouldBe((400_000m, PaymentStatus.Partial));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(600_000m);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(500_000m);
        (await PaymentsOfWalletAsync(member.Id)).ShouldContain(payment => payment.Id == paid.Id && payment.SubscriptionId == plan.Id);
    }

    [Fact]
    public async Task Pay_WalletSwitchedOffAndMemberDeactivated_StillSpendsTheirMoney()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 1_000_000m);
        var plan = await SellPlanAsync(client, token, member.Id);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false);
        await SendOkAsync<object>(client, token, HttpMethod.Post, $"/api/members/{member.Id}/deactivate");

        using var response = await PayPlanAsync(client, token, plan.Id, PlanPrice);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    [Fact]
    public async Task Pay_MoreThanTheBalance_Returns422AndTakesNothing()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 300_000m);
        var plan = await SellPlanAsync(client, token, member.Id);

        await ShouldRefuseAsync(PayPlanAsync(client, token, plan.Id, 300_001m), "Wallet.NotEnoughBalance");

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(300_000m);
        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(PlanPrice);
    }

    [Fact]
    public async Task Pay_ItemOfAMemberWithNoBalance_NeverUsesAnotherMembersWallet()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var rich = await AddMemberWithBalanceAsync(client, token, 5_000_000m);
        var other = await AddMemberAsync();
        var plan = await SellPlanAsync(client, token, other.Id);

        await ShouldRefuseAsync(PayPlanAsync(client, token, plan.Id, 100_000m), "Wallet.NotEnoughBalance");

        (await TestWallets.BalanceAsync(client, token, rich.Id)).ShouldBe(5_000_000m);
    }

    [Fact]
    public async Task Pay_CardioFromTheWallet_TakesItOff()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 200_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        var cardio = await RecordAsync(client, token, visit.Id, "Cardio", 40_000m);

        await SendOkAsync<PaymentResponse>(
            client, token, HttpMethod.Post, $"/api/service-charges/{cardio.Id}/payments", FromWallet(40_000m));

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(160_000m);
    }

    [Theory]
    [InlineData("Miscellaneous")]
    [InlineData("Analysis")]
    [InlineData("Other")]
    public async Task Pay_SaleAtTheDesk_Returns422BecauseTheMoneyIsSomeoneElses(string kind)
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 1_000_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        var sale = await RecordAsync(client, token, visit.Id, kind, 40_000m);

        await ShouldRefuseAsync(
            SendAsync(client, token, HttpMethod.Post, $"/api/service-charges/{sale.Id}/payments", FromWallet(40_000m)),
            "Wallet.CannotPayForThis");

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(1_000_000m);
    }

    // ---- The cafe ----

    [Fact]
    public async Task Pay_CafeOrderOnAccount_TakesItOff()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 200_000m);
        var order = await ReadAsync<CafeOrderResponse>(await OrderAsync(client, token, member.Id, price: 60_000m));

        await SendOkAsync<PaymentResponse>(
            client, token, HttpMethod.Post, $"/api/cafe/orders/{order.Id}/payments", FromWallet(60_000m));

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(140_000m);
    }

    [Fact]
    public async Task CreateOrder_PaidAtTheTillFromTheWallet_TakesItOffAndTheRestIsOwed()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 50_000m);

        var order = await ReadAsync<CafeOrderResponse>(
            await OrderAsync(client, token, member.Id, price: 60_000m, payment: FromWallet(50_000m)));

        (order.NetPaid, order.Outstanding).ShouldBe((50_000m, 10_000m));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task CreateOrder_MoreThanTheBalanceAtTheTill_WritesNoOrder()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 50_000m);

        await ShouldRefuseAsync(
            OrderAsync(client, token, member.Id, price: 60_000m, payment: FromWallet(60_000m)), "Wallet.NotEnoughBalance");

        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().CafeOrders
            .AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Pay_WalkInOrGuest_Returns422BecauseTheyHaveNoWallet()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var guest = await TestGuests.CheckInOkAsync(client, token);
        var order = await ReadAsync<CafeOrderResponse>(
            await OrderAsync(client, token, memberId: null, price: 60_000m, attendanceId: guest.Id));
        var cardio = await RecordAsync(client, token, guest.Id, "Cardio", 40_000m);

        await ShouldRefuseAsync(
            OrderAsync(client, token, memberId: null, price: 60_000m, payment: FromWallet(60_000m)), "Wallet.OnlyForMembers");
        await ShouldRefuseAsync(
            OrderAsync(client, token, memberId: null, price: 60_000m, guest.Id, FromWallet(60_000m)), "Wallet.OnlyForMembers");
        await ShouldRefuseAsync(
            SendAsync(client, token, HttpMethod.Post, $"/api/cafe/orders/{order.Id}/payments", FromWallet(60_000m)),
            "Wallet.OnlyForMembers");
        await ShouldRefuseAsync(
            SendAsync(client, token, HttpMethod.Post, $"/api/service-charges/{cardio.Id}/payments", FromWallet(40_000m)),
            "Wallet.OnlyForMembers");
    }

    // ---- تسویه یکجا ----

    [Fact]
    public async Task Settle_EveryItemFromTheWallet_ClearsTheDebtInOneHandover()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 1_200_000m);
        await SellPlanAsync(client, token, member.Id);
        var visit = await CheckInAsync(client, token, member.Id);
        await RecordAsync(client, token, visit.Id, "Cardio", 40_000m);
        (await OrderAsync(client, token, member.Id, price: 60_000m)).EnsureSuccessStatusCode().Dispose();
        var debt = await DebtAsync(client, token, member.Id);

        var settlement = await ReadAsync<SettlementResponse>(await SettleAsync(client, token, member.Id, 1_000_000m, debt.Items));

        settlement.RemainingDebt.ShouldBe(0m);
        settlement.Payments.Count.ShouldBe(3);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(200_000m);
        (await PaymentsOfWalletAsync(member.Id)).Count(payment => payment.SettlementId != null).ShouldBe(3);
    }

    [Fact]
    public async Task Settle_WithASaleTicked_Returns422EvenWhenTheAmountDoesNotReachIt()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 2_000_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        await RecordAsync(client, token, visit.Id, "Cardio", 40_000m);
        await RecordAsync(client, token, visit.Id, "Analysis", 200_000m);
        var debt = await DebtAsync(client, token, member.Id);

        await ShouldRefuseAsync(SettleAsync(client, token, member.Id, 40_000m, debt.Items), "Wallet.CannotPayForThis");

        // The same amount goes through once the آنالیز is left out.
        var payable = debt.Items.Where(item => item.ServiceKind != Domain.ServiceCharges.ServiceChargeKind.Analysis);
        (await SettleAsync(client, token, member.Id, 40_000m, payable)).EnsureSuccessStatusCode().Dispose();
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(1_960_000m);
    }

    [Fact]
    public async Task Settle_MoreThanTheBalance_Returns422AndPaysNothing()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 500_000m);
        await SellPlanAsync(client, token, member.Id);
        var debt = await DebtAsync(client, token, member.Id);

        await ShouldRefuseAsync(SettleAsync(client, token, member.Id, 600_000m, debt.Items), "Wallet.NotEnoughBalance");

        (await DebtAsync(client, token, member.Id)).Total.ShouldBe(PlanPrice);
    }

    // ---- The money comes back ----

    [Fact]
    public async Task CancelPlan_PaidPartlyFromTheWallet_PutsAllOfItThereAndSaysWhatCameInCash()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 500_000m);
        var plan = await SellPlanAsync(client, token, member.Id);
        (await PayPlanAsync(client, token, plan.Id, 500_000m)).EnsureSuccessStatusCode().Dispose();
        (await PayPlanAsync(client, token, plan.Id, 400_000m, "Cash")).EnsureSuccessStatusCode().Dispose();

        await SendOkAsync<object>(client, token, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(900_000m);
        var refunds = await RefundsAsync();
        refunds.ShouldAllBe(refund => refund.Method == PaymentMethod.Wallet && refund.WalletMemberId == member.Id);
        refunds.Select(refund => (refund.ArrivedBy, refund.Amount)).ShouldBe(
            [(PaymentMethod.Cash, 400_000m), (null, 500_000m)], ignoreOrder: true);
    }

    [Fact]
    public async Task CancelPlan_WalletFullAndSwitchedOff_StillReturnsTheMoney()
    {
        // The limits are for a charge. This money is the member's own, so it always goes back.
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, PlanPrice);
        var plan = await SellPlanAsync(client, token, member.Id);
        (await PayPlanAsync(client, token, plan.Id, PlanPrice)).EnsureSuccessStatusCode().Dispose();
        await TestWallets.ChargeOkAsync(client, token, member.Id, PlanPrice);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false, maxCharge: PlanPrice, maxBalance: PlanPrice);

        await SendOkAsync<object>(client, token, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(2 * PlanPrice);
    }

    [Fact]
    public async Task CancelOrder_PaidFromTheWallet_ReturnsTheMoneyToIt()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 100_000m);
        var order = await ReadAsync<CafeOrderResponse>(
            await OrderAsync(client, token, member.Id, price: 60_000m, payment: FromWallet(60_000m)));

        await SendOkAsync<object>(client, token, HttpMethod.Post, $"/api/cafe/orders/{order.Id}/cancel", new { reason = "اشتباه" });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    [Fact]
    public async Task VoidCardio_PaidFromTheWallet_ReturnsTheMoneyToIt()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 100_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        var cardio = await RecordAsync(client, token, visit.Id, "Cardio", 40_000m);
        await SendOkAsync<PaymentResponse>(
            client, token, HttpMethod.Post, $"/api/service-charges/{cardio.Id}/payments", FromWallet(40_000m));

        await SendOkAsync<object>(client, token, HttpMethod.Post, $"/api/service-charges/{cardio.Id}/void", new { reason = "اشتباه" });

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    [Fact]
    public async Task CancelCheckIn_PurchasesPaidFromTheWallet_ReturnsTheMoneyToIt()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 100_000m);
        var visit = await CheckInAsync(client, token, member.Id);
        var cardio = await RecordAsync(client, token, visit.Id, "Cardio", 40_000m);
        await SendOkAsync<PaymentResponse>(
            client, token, HttpMethod.Post, $"/api/service-charges/{cardio.Id}/payments", FromWallet(40_000m));
        var order = await ReadAsync<CafeOrderResponse>(
            await OrderAsync(client, token, member.Id, price: 60_000m, payment: FromWallet(60_000m)));
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(0m);

        await SendOkAsync<object>(
            client, token, HttpMethod.Post, $"/api/attendance/{visit.Id}/cancel", CancelCheckInBody.Cancel(voidCardio: true, order.Id));

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    // ---- At one moment ----

    /// <summary>
    /// Six ways of taking the whole balance at once: the first to get the member's lock takes it and
    /// the rest find nothing. Without the lock each would see the full balance.
    /// </summary>
    [Fact]
    public async Task Spend_SixWaysAtOnce_OnlyOneTakesTheBalance()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, PlanPrice);
        var plan = await SellPlanAsync(client, token, member.Id);
        var visit = await CheckInAsync(client, token, member.Id);
        var cardio = await RecordAsync(client, token, visit.Id, "Cardio", PlanPrice);
        var onAccount = await ReadAsync<CafeOrderResponse>(await OrderAsync(client, token, member.Id, PlanPrice));
        var product = await AddProductAsync(client, token, PlanPrice);
        var settled = await SellPlanAsync(client, token, member.Id);
        var toSettle = (await DebtAsync(client, token, member.Id)).Items.Where(item => item.Id == settled.Id).ToList();

        var responses = await Task.WhenAll(
            PayPlanAsync(client, token, plan.Id, PlanPrice),
            SettleAsync(client, token, member.Id, PlanPrice, toSettle),
            SendAsync(client, token, HttpMethod.Post, $"/api/service-charges/{cardio.Id}/payments", FromWallet(PlanPrice)),
            SendAsync(client, token, HttpMethod.Post, $"/api/cafe/orders/{onAccount.Id}/payments", FromWallet(PlanPrice)),
            OrderAsync(client, token, member.Id, product, attendanceId: null, FromWallet(PlanPrice)),
            SendAsync(client, token, HttpMethod.Post, $"/api/members/{member.Id}/wallet/withdrawals",
                new { amount = PlanPrice, method = "Cash", reason = "درخواست عضو", requestId = Guid.CreateVersion7() }));

        try
        {
            responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
            foreach (var refused in responses.Where(response => !response.IsSuccessStatusCode))
            {
                refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
                (await refused.ReadErrorCodeAsync()).ShouldBe("Wallet.NotEnoughBalance");
            }
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task CreateOrder_SeveralTillsAtOnce_NeverSpendMoreThanTheBalance()
    {
        var (client, token) = await SignInAsync(Roles.Staff);
        var member = await AddMemberWithBalanceAsync(client, token, 150_000m);
        var product = await AddProductAsync(client, token, 60_000m);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => OrderAsync(client, token, member.Id, product, attendanceId: null, FromWallet(60_000m))));
        var paid = responses.Count(response => response.StatusCode == HttpStatusCode.Created);
        foreach (var response in responses)
        {
            response.Dispose();
        }

        paid.ShouldBe(2);
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(30_000m);
    }

    /// <summary>
    /// The هوازی is voided while its payment waits for the member's lock. Trusting what was read
    /// before the lock would take the money for a charge nobody can void again, so it could never
    /// come back (§18 <i>Money back</i>).
    /// </summary>
    [Fact]
    public async Task Pay_CardioVoidedWhileThePaymentWaits_IsRefusedAndTakesNothing()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 100_000m);
        var cardio = await RecordAsync(client, token, (await CheckInAsync(client, token, member.Id)).Id, "Cardio", 40_000m);

        using var response = await PayWhileTheMemberIsLockedAsync(client, token, member.Id, cardio.Id, 40_000m, db =>
            db.Database.ExecuteSqlAsync(
                $"""
                UPDATE service_charges
                SET voided_at = now(), void_reason = 'اشتباه در ثبت', voided_by_user_id = recorded_by_user_id
                WHERE id = {cardio.Id}
                """,
                TestContext.Current.CancellationToken));

        (await response.ReadErrorCodeAsync()).ShouldBe("ServiceCharges.AlreadyVoided");
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    /// <summary>The same, for an amount corrected from 40,000 to 4,000: the old one would be an overpayment.</summary>
    [Fact]
    public async Task Pay_CardioAmountCorrectedWhileThePaymentWaits_IsRefusedAndTakesNothing()
    {
        var (client, token) = await SignInAsync(Roles.Owner);
        var member = await AddMemberWithBalanceAsync(client, token, 100_000m);
        var cardio = await RecordAsync(client, token, (await CheckInAsync(client, token, member.Id)).Id, "Cardio", 40_000m);

        using var response = await PayWhileTheMemberIsLockedAsync(client, token, member.Id, cardio.Id, 40_000m, db =>
            db.Database.ExecuteSqlAsync(
                $"UPDATE service_charges SET amount = 4000 WHERE id = {cardio.Id}", TestContext.Current.CancellationToken));

        (await response.ReadErrorCodeAsync()).ShouldBe("Payments.Overpayment");
        (await TestWallets.BalanceAsync(client, token, member.Id)).ShouldBe(100_000m);
    }

    // ---- Helpers ----

    /// <summary>
    /// Holds the member's lock as another request would, sends the payment, and once it is seen
    /// waiting for that lock makes <paramref name="change"/> and lets go. Nothing is left to luck: the
    /// payment has read the charge as it was, and goes on after the change.
    /// </summary>
    private async Task<HttpResponseMessage> PayWhileTheMemberIsLockedAsync(
        HttpClient client, string token, Guid memberId, Guid chargeId, decimal amount, Func<AppDbContext, Task> change)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await db.LockMemberAsync(memberId, TestContext.Current.CancellationToken);

        var payment = SendAsync(client, token, HttpMethod.Post, $"/api/service-charges/{chargeId}/payments", FromWallet(amount));
        await WaitUntilARequestWaitsForTheMemberAsync();

        await change(db);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);

        return await payment;
    }

    /// <summary>On a connection of its own: inside a transaction Postgres keeps showing the activity it first saw.</summary>
    private async Task WaitUntilARequestWaitsForTheMemberAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        for (var tries = 0; tries < 200; tries++)
        {
            var waiting = await db.Database
                .SqlQuery<int>(
                    $"""
                    SELECT count(*)::int AS "Value" FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%FROM members%FOR UPDATE%'
                    """)
                .SingleAsync(TestContext.Current.CancellationToken);
            if (waiting > 0)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The payment never came to wait for the member's lock.");
    }

    private static object FromWallet(decimal amount) => new { amount, method = "Wallet" };

    private async Task<(HttpClient Client, string Token)> SignInAsync(string role)
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "desk", role: role);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("desk", TestUsers.Password));
    }

    private async Task<Member> AddMemberAsync()
    {
        var suffix = Interlocked.Increment(ref _suffix);
        var member = TestMembers.Seed($"عضو {suffix}", $"+98918{suffix:D7}");

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    private async Task<Member> AddMemberWithBalanceAsync(HttpClient client, string token, decimal balance)
    {
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(client, token, member.Id, balance);

        return member;
    }

    /// <summary>A plan of ten sessions for <see cref="PlanPrice"/>, unpaid: the wallet is left alone.</summary>
    private async Task<SubscriptionResponse> SellPlanAsync(HttpClient client, string token, Guid memberId)
    {
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);

        return await SendOkAsync<SubscriptionResponse>(
            client, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", plan.BodyLeavingWallet);
    }

    /// <summary>A visit on the member's plan; a member without one gets it paid for, so it is no debt.</summary>
    private async Task<AttendanceResponse> CheckInAsync(HttpClient client, string token, Guid memberId)
    {
        await using (var scope = Fixture.CreateScope())
        {
            var hasPlan = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions
                .AnyAsync(subscription => subscription.MemberId == memberId, TestContext.Current.CancellationToken);
            if (!hasPlan)
            {
                var plan = await SellPlanAsync(client, token, memberId);
                (await PayPlanAsync(client, token, plan.Id, PlanPrice, "Cash")).EnsureSuccessStatusCode().Dispose();
            }
        }

        return await TestLockers.CheckInOkAsync(client, token, memberId);
    }

    private static async Task<ServiceChargeResponse> RecordAsync(
        HttpClient client, string token, Guid attendanceId, string kind, decimal amount)
    {
        if (kind != "Miscellaneous")
        {
            return await SendOkAsync<ServiceChargeResponse>(
                client, token, HttpMethod.Post, $"/api/attendance/{attendanceId}/service-charges", new { kind, amount, leaveWallet = true });
        }

        var sold = await SendOkAsync<List<ServiceChargeResponse>>(
            client, token, HttpMethod.Post, $"/api/attendance/{attendanceId}/service-charges/shop",
            new { items = new[] { new { description = "دستکش", quantity = 1, unitPrice = amount } } });

        return sold.ShouldHaveSingleItem();
    }

    private static async Task<Guid> AddProductAsync(HttpClient client, string token, decimal price)
    {
        var suffix = Interlocked.Increment(ref _suffix);
        var category = await SendOkAsync<ProductCategoryResponse>(
            client, token, HttpMethod.Post, "/api/cafe/categories", new { name = $"نوشیدنی {suffix}" });
        var product = await SendOkAsync<ProductResponse>(
            client, token, HttpMethod.Post, "/api/cafe/products", new { name = $"آب {suffix}", categoryId = category.Id, price });

        return product.Id;
    }

    /// <summary>One of a new product, on the member's account unless it is paid at the till; never paid by itself.</summary>
    private static async Task<HttpResponseMessage> OrderAsync(
        HttpClient client, string token, Guid? memberId, decimal price, Guid? attendanceId = null, object? payment = null) =>
            await OrderAsync(client, token, memberId, await AddProductAsync(client, token, price), attendanceId, payment);

    private static Task<HttpResponseMessage> OrderAsync(
        HttpClient client, string token, Guid? memberId, Guid productId, Guid? attendanceId, object? payment) =>
            SendAsync(client, token, HttpMethod.Post, "/api/cafe/orders",
                new { memberId, attendanceId, items = new[] { new { productId, quantity = 1 } }, payment, leaveWallet = true });

    private static Task<HttpResponseMessage> PayPlanAsync(
        HttpClient client, string token, Guid subscriptionId, decimal amount, string method = "Wallet") =>
            SendAsync(client, token, HttpMethod.Post, $"/api/subscriptions/{subscriptionId}/payments", new { amount, method });

    private static Task<HttpResponseMessage> SettleAsync(
        HttpClient client, string token, Guid memberId, decimal amount, IEnumerable<MemberDebtItemResponse> items) =>
            SendAsync(client, token, HttpMethod.Post, $"/api/members/{memberId}/settlements", new
            {
                amount,
                method = "Wallet",
                items = items.Select(item => new { kind = item.Kind.ToString(), id = item.Id, outstanding = item.Outstanding }),
            });

    private static Task<MemberDebtResponse> DebtAsync(HttpClient client, string token, Guid memberId) =>
        SendOkAsync<MemberDebtResponse>(client, token, HttpMethod.Get, $"/api/members/{memberId}/debt");

    private async Task<List<Payment>> PaymentsOfWalletAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .Where(payment => payment.WalletMemberId == memberId)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<Payment>> RefundsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .Where(payment => payment.Kind == PaymentKind.Refund)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ShouldRefuseAsync(Task<HttpResponseMessage> request, string code)
    {
        using var response = await request;

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity, code);
        (await response.ReadErrorCodeAsync()).ShouldBe(code);
    }

    private static async Task<T> SendOkAsync<T>(HttpClient client, string token, HttpMethod method, string path, object? body = null)
        where T : class =>
            await ReadAsync<T>(await SendAsync(client, token, method, path, body), path);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, string? path = null)
        where T : class
    {
        using (response)
        {
            response.IsSuccessStatusCode.ShouldBeTrue($"{path} answered {(int)response.StatusCode}.");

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
