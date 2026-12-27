using System.Net;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.OnlinePayments;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Domain.Discounts;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Discounts;

/// <summary>A plan sold at the desk with a code (BUSINESS_RULES.md §3 <i>Discount codes</i>, roadmap 17.8).</summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class DiscountedSaleTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string OtherPhone = "+989121234568";

    [Fact]
    public async Task Sell_WithACode_KeepsTheThreeFiguresAndOwesOnlyWhatIsLeft()
    {
        var (member, desk, token) = await SaleAsync();
        var code = await TestDiscounts.AddAsync(Fixture);

        using var response = await SellAsync(desk, token, member.Id, " yalda ");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("price").GetDecimal().ShouldBe(1_200_000m);
        body.GetProperty("discountAmount").GetDecimal().ShouldBe(300_000m);
        body.GetProperty("paymentStatus").GetString().ShouldBe("Unpaid");
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        (plan.FullPrice, plan.DiscountAmount, plan.Price, plan.DiscountCodeId).ShouldBe((1_500_000m, 300_000m, 1_200_000m, code.Id));

        // The sales history says what it was sold for, and the Owner's list what became of the code.
        var sale = (await GetOkAsync(desk, token, "/api/sales")).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        sale.GetProperty("amount").GetDecimal().ShouldBe(1_200_000m);
        sale.GetProperty("discountAmount").GetDecimal().ShouldBe(300_000m);
        sale.GetProperty("discountCode").GetString().ShouldBe("YALDA");
        var listed = (await GetOkAsync(desk, token, "/api/discount-codes")).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        listed.GetProperty("uses").GetInt32().ShouldBe(1);
        listed.GetProperty("totalDiscount").GetDecimal().ShouldBe(300_000m);
    }

    [Theory]
    [InlineData("NOROOZ", "Discounts.NotFound")]
    [InlineData("یلدا", "Discounts.NotFound")]
    [InlineData("A\0B", "Discounts.NotFound")]
    [InlineData("REZA", "Discounts.NotForThisMember")]
    [InlineData("BIG", "Discounts.CoversTheWholePrice")]
    public async Task Sell_WithACodeThatDoesNotFit_SaysWhyAndSellsNothing(string typed, string error)
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture, "REZA", memberId: (await AddMemberAsync(OtherPhone)).Id);
        await TestDiscounts.AddAsync(Fixture, "BIG", DiscountKind.Amount, 1_500_000m);

        using var response = await SellAsync(desk, token, member.Id, typed);

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, error);
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Sell_WithACodePastItsLastDay_SaysSo()
    {
        var (member, desk, token) = await SaleAsync();
        var code = await TestDiscounts.AddAsync(Fixture);
        await ExecuteAsync($"UPDATE discount_codes SET last_day = '2020-01-01' WHERE id = '{code.Id}'");

        using var response = await SellAsync(desk, token, member.Id, "YALDA");

        await ShouldFailAsync(response, HttpStatusCode.UnprocessableEntity, "Discounts.Expired");
    }

    [Fact]
    public async Task Renew_WithACode_TakesItOffTodaysPriceAndWithoutABodyTakesNothing()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);
        await SellAtTheDeskAsync(desk, token, member.Id);

        using var plain = await SendAsync(desk, token, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions/renew");
        using var discounted = await SendAsync(
            desk, token, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions/renew", new { discountCode = "YALDA" });

        plain.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await plain.ReadJsonAsync()).GetProperty("price").GetDecimal().ShouldBe(1_500_000m);
        discounted.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await discounted.ReadJsonAsync()).GetProperty("price").GetDecimal().ShouldBe(1_200_000m);
    }

    [Fact]
    public async Task Renew_AnotherPlanWasSoldSinceThePageWasOpened_SellsNothingAndKeepsTheCode()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);
        await SellAtTheDeskAsync(desk, token, member.Id);
        using (var queued = await SendAsync(desk, token, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions", new { sessionCount = 20 }))
        {
            queued.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        // The desk read the price of 10 sessions; the last in the line, which renewing sells, has 20.
        var renew = $"/api/members/{member.Id}/subscriptions/renew";
        using (var stale = await SendAsync(desk, token, HttpMethod.Post, renew, new { sessionCount = 10, discountCode = "YALDA" }))
        {
            await ShouldFailAsync(stale, HttpStatusCode.Conflict, "Subscriptions.ChangedConcurrently");
        }

        using var right = await SendAsync(desk, token, HttpMethod.Post, renew, new { sessionCount = 20, discountCode = "YALDA" });
        right.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await right.ReadJsonAsync()).GetProperty("price").GetDecimal().ShouldBe(2_400_000m);
        (await PlansAsync()).Count.ShouldBe(3);
    }

    [Fact]
    public async Task Staff_SeeThePriceWithACodeAndSellWithIt()
    {
        // §1: the desk uses a code; only the codes' own page is the Owner's.
        var (member, _, _) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);
        using var client = Fixture.CreateClient();
        var token = await client.LoginForAccessTokenAsync("staff", TestUsers.Password);

        var price = await GetOkAsync(client, token, $"/api/members/{member.Id}/discounted-price?code=YALDA&sessionCount=10");
        using var sale = await SellAsync(client, token, member.Id, "YALDA");

        price.GetProperty("price").GetDecimal().ShouldBe(1_200_000m);
        sale.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CheckIn_SellingAPlanWithACode_TakesItOff()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);

        using var response = await CheckInAsync(desk, token, member.Id, new { kind = "Membership", sessionCount = 10, discountCode = "YALDA" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        (await PlansAsync()).ShouldHaveSingleItem().Price.ShouldBe(1_200_000m);
    }

    [Fact]
    public async Task CheckIn_ASingleVisitWithACode_IsRefused()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);

        using var response = await CheckInAsync(desk, token, member.Id, new { kind = "SingleVisit", discountCode = "YALDA" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Sell_TheSameCodeAgain_IsRefusedUntilItsPlanIsCancelled()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture, maxUses: 1);
        using (var first = await SellAsync(desk, token, member.Id, "YALDA"))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        using (var second = await SellAsync(desk, token, member.Id, "YALDA"))
        {
            await ShouldFailAsync(second, HttpStatusCode.UnprocessableEntity, "Discounts.AlreadyUsed");
        }

        var other = await AddMemberAsync(OtherPhone);
        using (var others = await SellAsync(desk, token, other.Id, "YALDA"))
        {
            await ShouldFailAsync(others, HttpStatusCode.UnprocessableEntity, "Discounts.UsedUp");
        }

        await CancelTheOnlyPlanAsync(desk, token);

        using var again = await SellAsync(desk, token, other.Id, "YALDA");
        again.StatusCode.ShouldBe(HttpStatusCode.Created, await again.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Sell_TheLastUseToManyAtOnce_GivesItToOne()
    {
        var (first, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture, maxUses: 1);
        var members = new List<Guid> { first.Id };
        for (var i = 1; i < 6; i++)
        {
            members.Add((await AddMemberAsync($"+98912123457{i}")).Id);
        }

        var responses = await Task.WhenAll(members.Select(id => SellAsync(desk, token, id, "YALDA")));

        responses.Count(response => response.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(5);
        (await PlansAsync()).ShouldHaveSingleItem();
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Sell_TheSameMemberManyTimesAtOnce_UsesTheCodeOnce()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SellAsync(desk, token, member.Id, "YALDA")));

        responses.Count(response => response.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        (await PlansAsync()).ShouldHaveSingleItem();
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Database_ASecondPlanWithTheSameCode_IsRefused()
    {
        var (member, _, _) = await SaleAsync();
        var code = await TestDiscounts.AddAsync(Fixture);
        var discount = new AppliedDiscount(code.Id, 300_000m);
        var today = new DateOnly(2026, 12, 27);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Subscriptions.Add(Subscription.CreateMembership(member.Id, 10, SessionPrice, today, discount).Value);
        db.Subscriptions.Add(Subscription.CreateMembership(member.Id, 10, SessionPrice, today.AddDays(60), discount).Value);

        var failure = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        failure.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe("ix_subscriptions_discount_code_member");
    }

    [Fact]
    public async Task Refund_OfADiscountedPlan_IsNeverMoreThanWasPaid()
    {
        var (member, desk, token) = await SaleAsync();
        await TestDiscounts.AddAsync(Fixture);
        using var sold = await SellAsync(desk, token, member.Id, "YALDA");
        var id = (await sold.ReadJsonAsync()).GetProperty("id").GetGuid();

        using var tooMuch = await SendAsync(desk, token, HttpMethod.Post, $"/api/subscriptions/{id}/payments", new { amount = 1_500_000m, method = "Cash" });
        using var exact = await SendAsync(desk, token, HttpMethod.Post, $"/api/subscriptions/{id}/payments", new { amount = 1_200_000m, method = "Cash" });

        await ShouldFailAsync(tooMuch, HttpStatusCode.UnprocessableEntity, "Payments.Overpayment");
        exact.IsSuccessStatusCode.ShouldBeTrue(await exact.Content.ReadAsStringAsync(Ct));
        (await PaymentsAsync()).ShouldHaveSingleItem().Amount.ShouldBe(1_200_000m);
        await CancelTheOnlyPlanAsync(desk, token);
        (await PaymentsAsync()).Single(payment => payment.Kind == PaymentKind.Refund).Amount.ShouldBe(1_200_000m);
    }

    private async Task<(Domain.Members.Member Member, HttpClient Desk, string Token)> SaleAsync()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: SessionPrice, singleVisitPrice: 200_000m);
        var member = await AddMemberAsync();
        var (desk, token, _) = await DeskAsync();

        return (member, desk, token);
    }

    private static Task<HttpResponseMessage> SellAsync(HttpClient desk, string token, Guid memberId, string code) =>
        SendAsync(desk, token, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", new { sessionCount = 10, discountCode = code });

    private static Task<HttpResponseMessage> CheckInAsync(HttpClient desk, string token, Guid memberId, object sale) =>
        SendAsync(desk, token, HttpMethod.Post, $"/api/members/{memberId}/attendance/check-in", new { lockerId = TestLockers.IdOf(3), sale });

    private async Task CancelTheOnlyPlanAsync(HttpClient desk, string token)
    {
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        using var response = await SendAsync(
            desk, token, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف", refundMethod = "Cash", version = plan.Version });
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
    }
}
