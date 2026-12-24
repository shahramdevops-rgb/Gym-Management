using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Audit.ListAuditLogs;
using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.History.ListPayments;
using Gym.Application.Payments;
using Gym.Application.Reports;
using Gym.Application.Reports.GetFinancialReport;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// The wallet's rows in the payments table (BUSINESS_RULES.md §18, ADR 0013, roadmap 18.1): what the
/// database lets through, what a balance comes to, and that every place that took a payment to be on
/// an item reads one that is not.
/// </summary>
/// <remarks>
/// No endpoint writes a wallet row yet, so the rows are saved through the entity, as the handlers of
/// 18.3 will.
/// </remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class WalletTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static int _phoneSuffix;

    // ---- The balance ----

    [Fact]
    public async Task Balance_AllFourMovements_IsTheirSum()
    {
        var (_, _, userId) = await OwnerClientAsync();
        var (member, plan) = await AddMemberWithPlanAsync("علی رضایی");
        var (other, _) = await AddMemberWithPlanAsync("مریم کاظمی");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            Charge(member.Id, 500_000m, PaymentMethod.Cash, userId),
            Payment.RegisterForSubscription(plan.Id, 700_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value,
            Payment.RegisterRefundForSubscription(plan.Id, 700_000m, PaymentMethod.Wallet, null, "انصراف", userId, Now, member.Id).Value,
            Payment.RegisterForSubscription(plan.Id, 300_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value,
            Payment.RegisterWalletWithdrawal(member.Id, 200_000m, PaymentMethod.Cash, null, "درخواست عضو", userId, Now).Value,
            // Neither of these is this wallet's: money taken for the plan at the desk, another member's charge.
            Payment.RegisterForSubscription(plan.Id, 100_000m, PaymentMethod.Cash, null, userId, Now).Value,
            Charge(other.Id, 50_000m, PaymentMethod.Cash, userId));

        // 1,500,000 in, 700,000 out and back, 300,000 spent, 200,000 given back.
        (await BalanceAsync(member.Id)).ShouldBe(1_000_000m);
        (await BalanceAsync(other.Id)).ShouldBe(50_000m);
    }

    [Fact]
    public async Task Balance_MemberWhoNeverUsedAWallet_IsZero()
    {
        var (member, _) = await AddMemberWithPlanAsync("علی رضایی");

        (await BalanceAsync(member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task NetPaid_PaidFromTheWallet_CountsLikeAnyMethod()
    {
        // Why a wallet payment is an ordinary payment: debt and payment status need no change.
        var (_, _, userId) = await OwnerClientAsync();
        var (member, plan) = await AddMemberWithPlanAsync("علی رضایی");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            Payment.RegisterForSubscription(plan.Id, 300_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value,
            Payment.RegisterForSubscription(plan.Id, 100_000m, PaymentMethod.Cash, null, userId, Now).Value);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await PaymentLedger.GetNetPaidAsync(db, plan.Id, TestContext.Current.CancellationToken)).ShouldBe(400_000m);
    }

    // ---- What the database refuses, whoever writes it ----

    [Theory]
    [InlineData("on no item and no wallet", "Cash", 0, false, false)]
    [InlineData("the wallet charged from itself", "Wallet", 0, true, false)]
    [InlineData("an item paid from a wallet nobody owns", "Wallet", 1, false, false)]
    [InlineData("an item paid in cash that also names a wallet", "Cash", 1, true, false)]
    [InlineData("a charge inside a settlement", "Cash", 0, true, true)]
    [InlineData("two items at once", "Cash", 2, false, false)]
    [InlineData("two items at once from a wallet", "Wallet", 2, true, false)]
    public async Task Payments_WrongShapeInsertedDirectly_RejectedByTheDatabase(
        string what, string method, int items, bool onWallet, bool inSettlement)
    {
        var user = await TestUsers.CreateAsync(Fixture);
        var (member, plan) = await AddMemberWithPlanAsync("علی رضایی");

        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO payments (id, subscription_id, cafe_order_id, wallet_member_id, settlement_id, kind, amount, method, paid_at, received_by_user_id, created_at)
            VALUES (@id, @plan, @order, @wallet, @settlement, 'Payment', 30000, @method, now(), @user, now())
            """,
            connection);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("plan", items >= 1 ? plan.Id : DBNull.Value);
        // No such order: Postgres reads the row's own checks before its foreign keys.
        command.Parameters.AddWithValue("order", items == 2 ? Guid.CreateVersion7() : DBNull.Value);
        command.Parameters.AddWithValue("wallet", onWallet ? member.Id : DBNull.Value);
        command.Parameters.AddWithValue("settlement", inSettlement ? Guid.CreateVersion7() : DBNull.Value);
        command.Parameters.AddWithValue("method", method);
        command.Parameters.AddWithValue("user", user.Id);

        var exception = await Should.ThrowAsync<PostgresException>(
            () => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken), what);

        exception.ConstraintName.ShouldBe("ck_payments_one_target");
    }

    // ---- The five places that took every payment to be on an item (ADR 0013) ----

    [Fact]
    public async Task FinancialReport_AWalletCharge_IsASourceOfItsOwnAndNotTheCafes()
    {
        var (owner, token, userId) = await OwnerClientAsync();
        var (member, _) = await AddMemberWithPlanAsync("علی رضایی");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            Payment.RegisterWalletWithdrawal(member.Id, 200_000m, PaymentMethod.Cash, null, "درخواست عضو", userId, Now).Value);

        var today = await TodayAsync();
        var current = (await GetOkAsync<FinancialReportResponse>(
            owner, token, $"/api/reports/financial?from={today}&to={today}")).Current;

        Money(current, RevenueSource.WalletCharge).ShouldBe(new MoneyFlowResponse(1_000_000m, 200_000m, 800_000m));
        Money(current, RevenueSource.Cafe).ShouldBe(new MoneyFlowResponse(0m, 0m, 0m));
    }

    [Fact]
    public async Task GymHistory_AWalletCharge_IsListedWithItsMember()
    {
        var (owner, token, userId) = await OwnerClientAsync();
        var (member, plan) = await AddMemberWithPlanAsync("علی رضایی");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            Payment.RegisterForSubscription(plan.Id, 300_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value);

        var all = await GetOkAsync<PagedResponse<HistoryPaymentResponse>>(owner, token, "/api/payments");

        all.TotalCount.ShouldBe(2);
        var charge = all.Items.Single(item => item.Source == PaymentTargetKind.Wallet);
        charge.TargetId.ShouldBe(member.Id);
        charge.MemberId.ShouldBe(member.Id);
        charge.MemberFullName.ShouldBe("علی رضایی");
        charge.Amount.ShouldBe(1_000_000m);
        charge.TargetUndone.ShouldBeFalse();
        // What was paid from it is the plan's row, with the wallet as its method.
        all.Items.Single(item => item.Source == PaymentTargetKind.Subscription).Method.ShouldBe(PaymentMethod.Wallet);
    }

    [Fact]
    public async Task GymHistory_FilteredBySourceOrMember_FindsTheWalletsRows()
    {
        var (owner, token, userId) = await OwnerClientAsync();
        var (member, plan) = await AddMemberWithPlanAsync("علی رضایی");
        var (other, _) = await AddMemberWithPlanAsync("مریم کاظمی");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            Payment.RegisterForSubscription(plan.Id, 300_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value,
            Charge(other.Id, 50_000m, PaymentMethod.Cash, userId));

        var charges = await GetOkAsync<PagedResponse<HistoryPaymentResponse>>(owner, token, "/api/payments?source=Wallet");
        var ofMember = await GetOkAsync<PagedResponse<HistoryPaymentResponse>>(owner, token, $"/api/payments?memberId={member.Id}");

        // «شارژ کیف پول» is the charges; the plan paid from the wallet is under «اشتراک».
        charges.Items.Select(item => item.Amount).ShouldBe([1_000_000m, 50_000m], ignoreOrder: true);
        ofMember.Items.Select(item => item.Amount).ShouldBe([1_000_000m, 300_000m], ignoreOrder: true);
    }

    [Fact]
    public async Task MemberHistory_AWalletCharge_IsListedOnce()
    {
        var (owner, token, userId) = await OwnerClientAsync();
        var (member, plan) = await AddMemberWithPlanAsync("علی رضایی");
        await SaveAsync(
            Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId),
            Payment.RegisterForSubscription(plan.Id, 300_000m, PaymentMethod.Wallet, null, userId, Now, member.Id).Value);

        var page = await GetOkAsync<PagedResponse<PaymentHistoryResponse>>(owner, token, $"/api/members/{member.Id}/payments");

        // The plan's payment is the member's both by its item and by its wallet, and is one row.
        page.TotalCount.ShouldBe(2);
        page.Items.Single(item => item.TargetKind == PaymentTargetKind.Wallet).TargetId.ShouldBe(member.Id);
        page.Items.Single(item => item.TargetKind == PaymentTargetKind.Subscription).TargetId.ShouldBe(plan.Id);
    }

    [Fact]
    public async Task AuditLog_AWalletCharge_BelongsToItsMember()
    {
        var (owner, token, userId) = await OwnerClientAsync();
        var (member, _) = await AddMemberWithPlanAsync("علی رضایی");
        await SaveAsync(Charge(member.Id, 1_000_000m, PaymentMethod.Card, userId));

        var ofMember = await GetOkAsync<PagedResponse<AuditLogResponse>>(
            owner, token, $"/api/audit-logs?memberId={member.Id}&entityType=Payment");

        var row = ofMember.Items.ShouldHaveSingleItem();
        row.MemberId.ShouldBe(member.Id);
        row.MemberFullName.ShouldBe("علی رضایی");
    }

    // ---- Nothing writes one yet ----

    [Fact]
    public async Task RegisterPayment_WithTheWallet_IsRefused()
    {
        // The method exists, but no handler checks a balance before 18.3.
        var (owner, token, _) = await OwnerClientAsync();
        var (_, plan) = await AddMemberWithPlanAsync("علی رضایی");

        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/subscriptions/{plan.Id}/payments")
        {
            Content = JsonContent.Create(new { amount = 100_000m, method = "Wallet" }),
        };
        using var response = await owner.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("errors").GetProperty("method")[0].GetProperty("code").GetString()
            .ShouldBe("Payments.MethodInvalid");
    }

    // ---- Helpers ----

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    private static Payment Charge(Guid memberId, decimal amount, PaymentMethod method, Guid userId) =>
        Payment.RegisterWalletCharge(memberId, amount, method, null, userId, Now).Value;

    private static MoneyFlowResponse Money(FinancialPeriodResponse period, RevenueSource source) =>
        period.BySource.Single(row => row.Source == source).Money;

    private async Task<(HttpClient Client, string Token, Guid UserId)> OwnerClientAsync()
    {
        var user = await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password), user.Id);
    }

    private async Task<(Member Member, Subscription Plan)> AddMemberWithPlanAsync(string fullName)
    {
        var member = TestMembers.Seed(fullName, $"+98912{Interlocked.Increment(ref _phoneSuffix):D7}");
        var plan = Subscription.CreateMembership(member.Id, 12, 100_000m, new DateOnly(2026, 12, 1)).Value;

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        db.Subscriptions.Add(plan);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (member, plan);
    }

    private async Task SaveAsync(params Payment[] payments)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Payments.AddRange(payments);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<decimal> BalanceAsync(Guid memberId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await WalletLedger.GetBalanceAsync(db, memberId, TestContext.Current.CancellationToken);
    }

    private async Task<string> TodayAsync()
    {
        await using var scope = Fixture.CreateScope();

        return scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static async Task<T> GetOkAsync<T>(HttpClient client, string token, string path)
        where T : class
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var response = await client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, path);

        return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }
}
