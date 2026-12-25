using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Domain.Payments;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// Giving a cancelled online plan's money back (BUSINESS_RULES.md §17 <i>Cancelling and giving the
/// money back</i>, task 17.4): the cancel writes the refund and leaves the money to be sent; the Owner
/// sends it to the member's card and records the transfer's tracking number.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class OnlineRefundTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    // ---- The cancel ----

    [Fact]
    public async Task Cancel_APlanBoughtOnline_ListsItsMoneyToBeSentBack()
    {
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();

        await CancelThePlanAsync(desk, deskToken);

        var owed = (await RefundsToSendAsync(desk, deskToken)).ShouldHaveSingleItem();
        var purchase = await ThePurchaseAsync();
        owed.GetProperty("onlinePaymentId").GetGuid().ShouldBe(purchase.Id);
        owed.GetProperty("memberId").GetGuid().ShouldBe(member.Id);
        owed.GetProperty("fullName").GetString().ShouldBe("علی کریمی");
        owed.GetProperty("phoneNumber").GetString().ShouldBe(MemberPhone);
        owed.GetProperty("amount").GetDecimal().ShouldBe(1_800_000m);
        owed.GetProperty("cardNumber").GetString().ShouldBe(FakePaymentGateway.CardNumber);
        owed.GetProperty("referenceNumber").GetString().ShouldBe(purchase.ReferenceNumber);
        owed.GetProperty("daysSince").GetInt32().ShouldBe(0);
        var refund = (await PaymentsAsync()).Single(payment => payment.Kind == PaymentKind.Refund);
        purchase.RefundPaymentId.ShouldBe(refund.Id);
    }

    [Fact]
    public async Task RefundsToSend_OfADeactivatedMemberDaysLater_IsStillListedWithTheDays()
    {
        var (member, _, _) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await CancelThePlanAsync(desk, deskToken);
        await DeactivateAsync(member.Id);
        await ExecuteAsync("UPDATE payments SET paid_at = paid_at - interval '3 days'");

        var owed = (await RefundsToSendAsync(desk, deskToken)).ShouldHaveSingleItem();

        owed.GetProperty("daysSince").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task RefundsToSend_OfTwoMembers_ListsTheOldestCancelFirst()
    {
        var (first, _, _) = await BuyOnlineAsync();
        var (second, _, _) = await BuyOnlineAsync(phone: "+989121234568");
        var (desk, deskToken, _) = await DeskAsync();
        foreach (var plan in await PlansAsync())
        {
            await CancelAsync(desk, deskToken, plan.Id);
        }

        // The member who bought last was cancelled first.
        await ExecuteAsync(
            $"UPDATE payments SET paid_at = paid_at - interval '2 days' WHERE subscription_id IN (SELECT id FROM subscriptions WHERE member_id = '{second.Id}')");

        var owed = await RefundsToSendAsync(desk, deskToken);

        owed.Select(row => (row.GetProperty("memberId").GetGuid(), row.GetProperty("daysSince").GetInt32()))
            .ShouldBe([(second.Id, 2), (first.Id, 0)]);
    }

    [Fact]
    public async Task Cancel_APlanPaidAtTheDesk_LeavesNothingToSend()
    {
        var (member, _, _) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var plan = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using var paid = await SendAsync(
            desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{plan}/payments", new { amount = 100_000m, method = "Card" });
        paid.StatusCode.ShouldBe(HttpStatusCode.Created);

        await CancelThePlanAsync(desk, deskToken);

        (await RefundsToSendAsync(desk, deskToken)).ShouldBeEmpty();
    }

    // ---- The transfer ----

    [Fact]
    public async Task RecordRefundSent_ByTheOwner_LeavesTheListAndIsReadByEveryone()
    {
        var (member, site, siteToken) = await BuyOnlineAsync();
        var (desk, deskToken, ownerId) = await DeskAsync();
        await CancelThePlanAsync(desk, deskToken);
        var before = await PaymentsAsync();
        var purchase = await ThePurchaseAsync();

        (await RefundRowAsync(desk, deskToken, "/api/payments?Page=1&PageSize=10"))
            .GetProperty("onlineRefund").GetProperty("sentAt").ValueKind.ShouldBe(JsonValueKind.Null);
        (await RefundRowAsync(site, siteToken, "/api/site/me/payments?Page=1&PageSize=10"))
            .GetProperty("onlineRefund").GetProperty("sentAt").ValueKind.ShouldBe(JsonValueKind.Null);

        using var response = await RecordAsync(desk, deskToken, purchase.Id, " 140510041234 ");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
        (await RefundsToSendAsync(desk, deskToken)).ShouldBeEmpty();
        var row = await ThePurchaseAsync();
        row.RefundTrackingNumber.ShouldBe("140510041234");
        row.RefundSentByUserId.ShouldBe(ownerId);
        row.RefundSentAt.ShouldNotBeNull();

        // The gym's history, the member's profile and the member's own app read it beside the refund.
        foreach (var (client, token, path) in new[]
        {
            (desk, deskToken, "/api/payments?Page=1&PageSize=10"),
            (desk, deskToken, $"/api/members/{member.Id}/payments?Page=1&PageSize=10"),
            (site, siteToken, "/api/site/me/payments?Page=1&PageSize=10"),
        })
        {
            (await RefundRowAsync(client, token, path)).GetProperty("onlineRefund").GetProperty("trackingNumber").GetString()
                .ShouldBe("140510041234", path);
        }

        // No money moved in the books: the refund was counted at the cancel, and a payment is never edited.
        (await PaymentsAsync()).Select(payment => (payment.Id, payment.Kind, payment.Amount, payment.ReferenceNumber, payment.PaidAt))
            .ShouldBe(before.Select(payment => (payment.Id, payment.Kind, payment.Amount, payment.ReferenceNumber, payment.PaidAt)));
    }

    [Fact]
    public async Task RecordRefundSent_NotCancelledOrASecondTime_IsRefused()
    {
        await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var purchase = await ThePurchaseAsync();

        using var early = await RecordAsync(desk, deskToken, purchase.Id, "123");
        await CancelThePlanAsync(desk, deskToken);
        using var first = await RecordAsync(desk, deskToken, purchase.Id, "123");
        using var second = await RecordAsync(desk, deskToken, purchase.Id, "456");

        await ShouldFailAsync(early, HttpStatusCode.UnprocessableEntity, "OnlinePayments.NoRefundOwed");
        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldFailAsync(second, HttpStatusCode.UnprocessableEntity, "OnlinePayments.RefundAlreadySent");
        (await ThePurchaseAsync()).RefundTrackingNumber.ShouldBe("123");
    }

    [Fact]
    public async Task RecordRefundSent_ManyAtOnce_KeepsExactlyOne()
    {
        await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await CancelThePlanAsync(desk, deskToken);
        var purchase = await ThePurchaseAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(1, 5).Select(number => RecordAsync(desk, deskToken, purchase.Id, $"{number}")));

        responses.Count(response => response.StatusCode == HttpStatusCode.NoContent).ShouldBe(1);
        responses.Where(response => response.StatusCode != HttpStatusCode.NoContent)
            .ShouldAllBe(response => response.StatusCode == HttpStatusCode.Conflict || response.StatusCode == HttpStatusCode.UnprocessableEntity);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task RecordRefundSent_BlankNumberOrUnknownPurchase_IsRefused()
    {
        await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await CancelThePlanAsync(desk, deskToken);
        var purchase = await ThePurchaseAsync();

        using var blank = await RecordAsync(desk, deskToken, purchase.Id, "  ");
        using var tooLong = await RecordAsync(desk, deskToken, purchase.Id, new string('1', Payment.ReferenceNumberMaxLength + 1));
        using var unknown = await RecordAsync(desk, deskToken, Guid.CreateVersion7(), "123");

        blank.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await blank.Content.ReadAsStringAsync(Ct)).ShouldContain("OnlinePayments.RefundTrackingNumberRequired");
        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooLong.Content.ReadAsStringAsync(Ct)).ShouldContain("OnlinePayments.RefundTrackingNumberTooLong");
        await ShouldFailAsync(unknown, HttpStatusCode.NotFound, "OnlinePayments.NotFound");
    }

    [Fact]
    public async Task RecordRefundSent_ByStaffOrTheMember_IsRefused()
    {
        var (_, site, siteToken) = await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await CancelThePlanAsync(desk, deskToken);
        var purchase = await ThePurchaseAsync();
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "sara", role: Roles.Staff);
        var staff = Fixture.CreateClient();
        var staffToken = await staff.LoginForAccessTokenAsync("sara", TestUsers.Password);

        using var byStaff = await RecordAsync(staff, staffToken, purchase.Id, "123");
        using var byMember = await RecordAsync(site, siteToken, purchase.Id, "123");

        byStaff.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        byMember.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ThePurchaseAsync()).RefundSentAt.ShouldBeNull();
    }

    // ---- The database's own guards ----

    [Theory]
    [InlineData("UPDATE online_payments SET refund_sent_at = NULL", "ck_online_payments_refund_sent")]
    [InlineData("UPDATE online_payments SET refund_tracking_number = NULL", "ck_online_payments_refund_sent")]
    [InlineData("UPDATE online_payments SET refund_payment_id = NULL", "ck_online_payments_refund_sent")]
    [InlineData("UPDATE online_payments SET status = 'Failed', payment_id = NULL, accepted_at = NULL", "ck_online_payments_refund_of_paid")]
    [InlineData("UPDATE online_payments SET refund_payment_id = payment_id", "ck_online_payments_refund_of_paid")]
    public async Task Database_ABrokenTransfer_IsRefused(string sql, string constraint)
    {
        await BuyOnlineAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await CancelThePlanAsync(desk, deskToken);
        using var recorded = await RecordAsync(desk, deskToken, (await ThePurchaseAsync()).Id, "123");
        recorded.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(sql));

        exception.ConstraintName.ShouldBe(constraint);
    }

    private async Task CancelThePlanAsync(HttpClient desk, string token)
    {
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        await CancelAsync(desk, token, plan.Id);
    }

    private static async Task CancelAsync(HttpClient desk, string token, Guid planId)
    {
        using var response = await SendAsync(desk, token, HttpMethod.Post, $"/api/subscriptions/{planId}/cancel", new { reason = "انصراف" });
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
    }

    private static Task<HttpResponseMessage> RecordAsync(HttpClient client, string token, Guid onlinePaymentId, string trackingNumber) =>
        SendAsync(client, token, HttpMethod.Post, $"/api/online-payments/{onlinePaymentId}/refund-sent", new { trackingNumber });

    private static async Task<List<JsonElement>> RefundsToSendAsync(HttpClient desk, string token) =>
        [.. (await GetOkAsync(desk, token, "/api/reports/needs-attention")).GetProperty("refundsToSend").EnumerateArray()];

    /// <summary>The one refund of a list of payments; the payment beside it carries no transfer.</summary>
    private static async Task<JsonElement> RefundRowAsync(HttpClient client, string token, string path)
    {
        var rows = (await GetOkAsync(client, token, path)).GetProperty("items").EnumerateArray().ToList();
        rows.Single(row => row.GetProperty("kind").GetString() == "Payment")
            .GetProperty("onlineRefund").ValueKind.ShouldBe(JsonValueKind.Null);

        return rows.Single(row => row.GetProperty("kind").GetString() == "Refund");
    }

    private async Task<OnlinePayment> ThePurchaseAsync()
    {
        var payment = (await PaymentsAsync()).Single(row => row.Kind == PaymentKind.Payment && row.Method == PaymentMethod.Online);

        return await PurchaseOfAsync(payment.Id);
    }
}
