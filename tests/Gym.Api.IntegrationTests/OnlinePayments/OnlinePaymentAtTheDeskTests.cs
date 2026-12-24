using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Common.Sms;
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
        var member = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var history = await GetOkAsync(desk, deskToken, $"/api/payments?From={today}&To={today}&Page=1&PageSize=10");
        var ofMember = await GetOkAsync(desk, deskToken, $"/api/members/{member}/payments?Page=1&PageSize=10");
        var report = await GetOkAsync(desk, deskToken, $"/api/reports/financial?From={today}&To={today}");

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
            INSERT INTO online_payments (id, member_id, session_count, session_price, amount, status, started_at, authority, payment_id, accepted_at, settled_at, created_at)
            SELECT gen_random_uuid(), member_id, session_count, session_price, amount,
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
            INSERT INTO online_payments (id, member_id, session_count, session_price, amount, status, started_at, authority, reference_number, settled_at, created_at)
            SELECT gen_random_uuid(), member_id, session_count, session_price, amount, 'Failed', started_at, 'another', reference_number, settled_at, created_at
            FROM online_payments
            """);
    }

    /// <summary>A plan of 12 sessions bought and paid on the site; returns its member.</summary>
    private async Task<Guid> BuyOnlineAsync(int returns = 1)
    {
        var (member, client, token) = await BuyerAsync();
        var (_, authority) = await StartOkAsync(client, token, sessions: 12);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        for (var i = 0; i < returns; i++)
        {
            await ReturnAsync(client, authority);
        }

        return member.Id;
    }

    private static async Task<JsonElement> GetOkAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));

        return await response.ReadJsonAsync();
    }
}
