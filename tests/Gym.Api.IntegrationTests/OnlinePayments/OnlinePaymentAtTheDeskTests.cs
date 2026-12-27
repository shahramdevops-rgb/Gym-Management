using System.Globalization;
using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Common.Sms;
using Gym.Application.Notifications.SendDailySms;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// A plan bought online beside the desk's own work (BUSINESS_RULES.md §17 <i>In the panel</i>, task
/// 17.2): the desk never takes money «از درگاه», cancelling gives it back, no screen breaks on a
/// payment nobody received, and the database holds the rules too.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class OnlinePaymentAtTheDeskTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    // ---- The desk's own payments ----

    [Fact]
    public async Task RegisterPayment_OnlineAtTheDesk_IsRefused()
    {
        var (member, _, _) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var plan = await SellAtTheDeskAsync(desk, deskToken, member.Id);

        using var response = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{plan}/payments", new { amount = 100_000m, method = "Online" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Payments.MethodInvalid");
        (await PaymentsAsync()).ShouldBeEmpty();
    }

    // ---- What was bought online ----

    [Fact]
    public async Task Cancel_APlanBoughtOnline_GivesTheMoneyBackInTheStaffUsersName()
    {
        await BuyOnlineAsync();
        var (desk, deskToken, userId) = await DeskAsync();
        var plan = (await PlansAsync()).ShouldHaveSingleItem();

        using var response = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" });

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
        var refund = (await PaymentsAsync()).Single(payment => payment.Kind == PaymentKind.Refund);
        refund.Method.ShouldBe(PaymentMethod.Online);
        refund.Amount.ShouldBe(1_800_000m);
        refund.ReceivedByUserId.ShouldBe(userId);
    }

    [Fact]
    public async Task HistoryAndReport_WithAPaymentNobodyReceived_CountItWithNoName()
    {
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();

        var history = await GetOkAsync(desk, deskToken, $"/api/payments?{TodayRange()}&Page=1&PageSize=10");
        var ofMember = await GetOkAsync(desk, deskToken, $"/api/members/{member.Id}/payments?Page=1&PageSize=10");
        var report = await GetOkAsync(desk, deskToken, $"/api/reports/financial?{TodayRange()}");

        var row = history.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("method").GetString().ShouldBe("Online");
        row.GetProperty("receivedByFullName").ValueKind.ShouldBe(JsonValueKind.Null);
        ofMember.GetProperty("items").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("receivedByUserId").ValueKind.ShouldBe(JsonValueKind.Null);
        var current = report.GetProperty("current");
        current.GetProperty("revenue").GetProperty("net").GetDecimal().ShouldBe(1_800_000m);
        current.GetProperty("byStaff").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("userId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task ReportSummaryAndDailyReport_WithMoneyPaidOnline_CountItInReceived()
    {
        // Task 17.4: until then «دریافتی» was added up from the desk's three methods alone, so money
        // paid online was in the revenue and in none of these.
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var plan = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var paid = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{plan}/payments", new { amount = 100_000m, method = "Card" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        var report = await GetOkAsync(desk, deskToken, $"/api/reports/financial?{TodayRange()}");
        var summary = await GetOkAsync(desk, deskToken, "/api/reports/today");
        await using var scope = Fixture.CreateScope();
        var daily = await scope.ServiceProvider.GetRequiredService<DailyReportCandidate>()
            .FiguresAsync(scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today(), Ct);

        var received = report.GetProperty("current").GetProperty("receivedByMethod").EnumerateArray()
            .ToDictionary(row => row.GetProperty("method").GetString()!, row => row.GetProperty("money").GetProperty("net").GetDecimal());
        received["Online"].ShouldBe(1_800_000m);
        received["Card"].ShouldBe(100_000m);
        summary.GetProperty("received").GetDecimal().ShouldBe(1_900_000m);
        daily.Received.ShouldBe(1_900_000m);
        daily.Online.ShouldBe(1_800_000m);
        daily.Card.ShouldBe(100_000m);
    }

    [Fact]
    public async Task SalesHistory_APlanBoughtOnlineAndOneSoldAtTheDesk_TellThemApart()
    {
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var sold = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var paid = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{sold}/payments", new { amount = 100_000m, method = "Cash" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        var sales = (await GetOkAsync(desk, deskToken, $"/api/sales?{TodayRange()}&Page=1&PageSize=10")).GetProperty("items")
            .EnumerateArray().ToDictionary(row => row.GetProperty("id").GetGuid());
        var totals = await GetOkAsync(desk, deskToken, $"/api/sales/totals?{TodayRange()}");
        var ofMember = (await GetOkAsync(desk, deskToken, $"/api/members/{member.Id}/subscriptions?Page=1&PageSize=10")).GetProperty("items")
            .EnumerateArray().ToDictionary(row => row.GetProperty("id").GetGuid());

        var bought = sales.Keys.Single(id => id != sold);
        sales[bought].GetProperty("boughtOnline").GetBoolean().ShouldBeTrue();
        sales[bought].GetProperty("recordedByFullName").ValueKind.ShouldBe(JsonValueKind.Null);
        sales[sold].GetProperty("boughtOnline").GetBoolean().ShouldBeFalse();
        ofMember[bought].GetProperty("paidOnline").GetDecimal().ShouldBe(1_800_000m);
        ofMember[sold].GetProperty("paidOnline").GetDecimal().ShouldBe(0m);
        // What the Owner holds the drawer against, with the part no drawer has.
        totals.GetProperty("netPaidWithPriorDebt").GetDecimal().ShouldBe(1_900_000m);
        totals.GetProperty("netPaidWithPriorDebtOnline").GetDecimal().ShouldBe(1_800_000m);
    }

    [Fact]
    public async Task PaymentsHistory_FilteredByOnline_ReturnsOnlyWhatWasPaidOnline()
    {
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var sold = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var paid = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{sold}/payments", new { amount = 100_000m, method = "Cash" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        var online = await GetOkAsync(desk, deskToken, $"/api/payments?{TodayRange()}&Method=Online&Page=1&PageSize=10");
        var totals = await GetOkAsync(desk, deskToken, $"/api/payments/totals?{TodayRange()}&Method=Online");

        online.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("amount").GetDecimal().ShouldBe(1_800_000m);
        totals.GetProperty("received").GetDecimal().ShouldBe(1_800_000m);
    }

    [Fact]
    public async Task AuditLog_OfAPurchase_NamesItsMemberAndIsFoundByThem()
    {
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();

        var rows = (await GetOkAsync(desk, deskToken, $"/api/audit-logs?MemberId={member.Id}&EntityType=OnlinePayment&Page=1&PageSize=10"))
            .GetProperty("items").EnumerateArray().ToList();

        rows.ShouldNotBeEmpty();
        rows.ShouldAllBe(row => row.GetProperty("memberFullName").GetString() == "علی کریمی");
    }

    [Fact]
    public async Task Paid_WithTheReceiptAndTheWelcomeOn_AsksForBothOnce()
    {
        await ExecuteAsync("UPDATE sms_settings SET enabled = true, subscription_receipt_enabled = true, welcome_enabled = true");
        var receipts = (RecordingSmsJobScheduler)Fixture.Services.GetRequiredService<ISubscriptionReceiptScheduler>();
        var welcomes = (RecordingSmsJobScheduler)Fixture.Services.GetRequiredService<IWelcomeScheduler>();
        receipts.Clear();
        welcomes.Clear();

        await BuyOnlineAsync(returns: 2);

        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        receipts.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(plan.Id);
        welcomes.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(plan.Id);
    }

    /// <summary>Today as a range, as every endpoint asks for one.</summary>
    private string TodayRange()
    {
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return $"From={today}&To={today}";
    }

    // ---- The database's own guards ----

    [Theory]
    [InlineData("UPDATE payments SET received_by_user_id = (SELECT id FROM users LIMIT 1)", "ck_payments_received_by")]
    [InlineData("UPDATE payments SET method = 'Cash'", "ck_payments_received_by")]
    [InlineData("UPDATE online_payments SET payment_id = NULL", "ck_online_payments_paid_with_payment")]
    [InlineData("UPDATE online_payments SET status = 'Failed', accepted_at = NULL", "ck_online_payments_paid_with_payment")]
    [InlineData("UPDATE online_payments SET authority = NULL", "ck_online_payments_paid_at_the_bank")]
    [InlineData("UPDATE online_payments SET accepted_at = NULL", "ck_online_payments_accepted_at")]
    [InlineData("UPDATE online_payments SET status = 'Failed', payment_id = NULL", "ck_online_payments_accepted_at")]
    [InlineData("UPDATE online_payments SET amount = amount - 1", "ck_online_payments_amount_is_the_price")]
    [InlineData("UPDATE online_payments SET settled_at = NULL", "ck_online_payments_settled_at")]
    [InlineData("UPDATE online_payments SET session_count = 31, amount = 31 * session_price", "ck_online_payments_session_count")]
    [InlineData("UPDATE online_payments SET status = 'Lost', payment_id = NULL, accepted_at = NULL", "ck_online_payments_status")]
    public async Task Database_ABrokenRow_IsRefused(string sql, string constraint)
    {
        await DeskAsync();
        await BuyOnlineAsync();

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(sql));

        exception.ConstraintName.ShouldBe(constraint);
    }

    [Theory]
    [InlineData("authority", "ix_online_payments_authority")]
    [InlineData("payment_id", "ix_online_payments_payment_id")]
    public async Task Database_TheSameMoneyTwice_IsRefused(string column, string index)
    {
        await BuyOnlineAsync();
        var authority = column == "authority" ? "authority" : "'another'";

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(
            $"""
            INSERT INTO online_payments (id, member_id, purpose, session_count, session_price, amount, status, started_at, authority, payment_id, accepted_at, settled_at, created_at)
            SELECT gen_random_uuid(), member_id, purpose, session_count, session_price, amount,
                   {(column == "authority" ? "'Failed'" : "status")}, started_at, {authority},
                   {(column == "authority" ? "NULL, NULL" : "payment_id, accepted_at")}, settled_at, created_at
            FROM online_payments
            """));

        exception.ConstraintName.ShouldBe(index);
    }

    [Fact]
    public async Task Database_TheBanksReferenceTwice_IsAccepted()
    {
        // On purpose (§17): a number the bank gave twice must not stop real money from being recorded.
        await BuyOnlineAsync();

        await ExecuteAsync(
            """
            INSERT INTO online_payments (id, member_id, purpose, session_count, session_price, amount, status, started_at, authority, reference_number, settled_at, created_at)
            SELECT gen_random_uuid(), member_id, purpose, session_count, session_price, amount, 'Failed', started_at, 'another', reference_number, settled_at, created_at
            FROM online_payments
            """);
    }
}
