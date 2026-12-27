using System.Net;

using Gym.Api.Configuration;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// The member back from the bank: <c>GET /api/site/payments/return</c>, and what the purchase's page
/// then shows (BUSINESS_RULES.md §17 <i>The payment</i>, task 17.2).
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class ReturnFromGatewayTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    // ---- Paid ----

    [Fact]
    public async Task Return_Paid_WritesThePlanAndItsPayment()
    {
        var (member, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token, sessions: 12);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        var location = await ReturnAsync(client, authority);

        location.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}");
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today();
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        plan.MemberId.ShouldBe(member.Id);
        plan.TotalSessions.ShouldBe(12);
        plan.DurationDays.ShouldBe(45);
        plan.Price.ShouldBe(1_800_000m);
        plan.StartDate.ShouldBe(today);

        var payment = (await PaymentsAsync()).ShouldHaveSingleItem();
        payment.SubscriptionId.ShouldBe(plan.Id);
        payment.Kind.ShouldBe(PaymentKind.Payment);
        payment.Method.ShouldBe(PaymentMethod.Online);
        payment.Amount.ShouldBe(1_800_000m);
        payment.ReceivedByUserId.ShouldBeNull();
        payment.ReferenceNumber.ShouldNotBeNullOrEmpty();

        var row = await RowAsync(id);
        row.Status.ShouldBe(OnlinePaymentStatus.Paid);
        row.PaymentId.ShouldBe(payment.Id);
        row.ReferenceNumber.ShouldBe(payment.ReferenceNumber);
        row.CardNumber.ShouldBe(FakePaymentGateway.CardNumber);

        var page = await PurchaseAsync(client, token, id);
        page.GetProperty("status").GetString().ShouldBe("Paid");
        page.GetProperty("referenceNumber").GetString().ShouldBe(payment.ReferenceNumber);
        page.GetProperty("startDate").GetString().ShouldBe(plan.StartDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        page.GetProperty("endDate").GetString().ShouldBe(plan.EndDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        page.TryGetProperty("cardNumber", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Return_PaidWithAPlanRunning_QueuesTheNewOneAfterIt()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        var (_, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);

        var plans = await PlansAsync();
        plans.Count.ShouldBe(2);
        plans[1].TotalSessions.ShouldBe(12);
        plans[1].StartDate.ShouldBe(plans[0].EndDate.AddDays(1));
    }

    [Fact]
    public async Task Return_PaidAfterThePriceChanged_SellsAtThePriceItStartedWith()
    {
        var (_, client, token) = await BuyerAsync();
        var (_, authority) = await StartOkAsync(client, token, sessions: 12);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 200_000m);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);

        (await PlansAsync()).ShouldHaveSingleItem().Price.ShouldBe(1_800_000m);
        (await PaymentsAsync()).ShouldHaveSingleItem().Amount.ShouldBe(1_800_000m);
    }

    // ---- More than once ----

    [Fact]
    public async Task Return_OpenedAgainAfterItWasPaid_WritesNothingMore()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        var again = await ReturnAsync(client, authority, status: "NOK");

        again.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}?cancelled=1");
        (await PlansAsync()).ShouldHaveSingleItem();
        (await PaymentsAsync()).ShouldHaveSingleItem();
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
    }

    [Fact]
    public async Task Return_ManyAtOnce_WriteOnePlanAndOnePayment()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ReturnAsync(client, authority)));

        (await PlansAsync()).ShouldHaveSingleItem();
        (await PaymentsAsync()).ShouldHaveSingleItem();
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
    }

    [Fact]
    public async Task Return_VerifiedBeforeTheAppStopped_IsStillWritten()
    {
        // The gateway said yes and the app stopped before saving: the row is open, the money is the gym's.
        var (member, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Verified);
        await DeactivateAsync(member.Id);

        await ReturnAsync(client, authority);

        // Even for a member deactivated since: the desk cancels it and gives the money back.
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
        (await PaymentsAsync()).ShouldHaveSingleItem();
    }

    // ---- Not paid ----

    [Fact]
    public async Task Return_ClaimingSuccessWhileNothingIsPaid_IsNotBelieved()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);

        await ReturnAsync(client, authority, status: "OK");

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
        (await PlansAsync()).ShouldBeEmpty();
        (await PurchaseAsync(client, token, id)).GetProperty("status").GetString().ShouldBe("Open");
    }

    [Fact]
    public async Task Return_Cancelled_LeavesNoPlanAndNoDebt()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Failed);

        var location = await ReturnAsync(client, authority, status: "NOK");

        location.Query.ShouldBe("?cancelled=1");
        (await PurchaseAsync(client, token, id)).GetProperty("status").GetString().ShouldBe("Failed");
        (await PlansAsync()).ShouldBeEmpty();
        (await PaymentsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Return_CancelledWhileTheGatewayStillSaysInBank_StaysOpenAndTellsThePage()
    {
        // What Zarinpal's sandbox does: «NOK» in the address, IN_BANK for an answer. The address only
        // chooses the page's words; the payment stays open, since only the gateway can close it.
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);

        var location = await ReturnAsync(client, authority, status: "NOK");

        location.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}?cancelled=1");
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Return_PaidWhateverTheAddressSays_IsWritten()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority, status: "NOK");

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Return_PaidOnASecondTryAfterAFailedOne_IsWritten()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Failed);
        await ReturnAsync(client, authority, status: "NOK");

        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("?Authority=A000000000000000000000000000000000001&Status=OK")]
    [InlineData("?Status=OK")]
    [InlineData("")]
    [InlineData("?Authority=%00")]
    [InlineData("?Authority=A%27%20OR%201=1")]
    [InlineData("?Authority=A00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000001")]
    public async Task Return_NamingNoPaymentOfTheGym_GoesToTheAppAndDoesNothing(string query)
    {
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync($"/api/site/payments/return{query}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldBe(GymApiFactory.PurchaseResultUrl);
    }

    [Fact]
    public async Task Return_WhenItCannotBeSettledNow_StillGoesToThePurchase()
    {
        // Someone who has just paid must not meet an error page: theirs says «not known yet».
        await BuyerAsync();
        var broken = new ScriptedPaymentGateway
        {
            OnStart = _ => new GatewayStart("A000000000000000000000000000000000002", "https://gym.test/pay/#A2"),
            OnAsk = _ => throw new InvalidOperationException("broken"),
        };
        using var client = Fixture.CreateClient(
            new Dictionary<string, string?>(),
            builder => builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped<IPaymentGateway>(_ => broken))));
        var (id, authority) = await StartOkAsync(client, await SignInAsync(client));

        var location = await ReturnAsync(client, authority);

        location.ToString().ShouldBe($"{GymApiFactory.PurchaseResultUrl}/{id}");
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Return_MoreThanTheLimitFromOneAddress_IsTurnedAway()
    {
        using var client = Fixture.CreateClient(new Dictionary<string, string?> { [$"{SitePaymentReturnRateLimitOptions.SectionName}:PermitLimit"] = "1" });
        await ReturnAsync(client, "A1");

        using var second = await client.GetAsync("/api/site/payments/return?Authority=A1", Ct);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    // ---- Paid, but the plan can no longer be sold ----

    [Fact]
    public async Task Return_PaidByAMemberDeactivatedMeanwhile_IsNotVerified()
    {
        var (member, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        await DeactivateAsync(member.Id);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);

        await ShouldBeLeftUnverifiedAsync(id, authority);
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Return_PaidAfterTheDeskSoldTheNextPlan_IsNotVerified()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        var (id, authority) = await StartOkAsync(client, token);
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, authority);

        await ShouldBeLeftUnverifiedAsync(id, authority);
        (await PlansAsync()).Count.ShouldBe(2, "only the desk's two.");
        (await PurchaseAsync(client, token, id)).GetProperty("status").GetString().ShouldBe("NotAccepted");
    }

    [Fact]
    public async Task Return_TwoPurchasesOpenAtOnceAndBothPaid_OnlyTheFirstIsTaken()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await SellAtTheDeskAsync(desk, deskToken, member.Id);
        var first = await StartOkAsync(client, token);
        var second = await StartOkAsync(client, token);
        Bank.Tell(first.Authority, GatewayPaymentState.Paid);
        Bank.Tell(second.Authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, first.Authority);
        await ReturnAsync(client, second.Authority);

        (await RowAsync(first.Id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        await ShouldBeLeftUnverifiedAsync(second.Id, second.Authority);
        (await PaymentsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Return_TwoPurchasesPaidWithNoPlanBefore_OnlyTheFirstIsTaken()
    {
        // Both at the bank before either was paid, so starting the second could not find the first paid.
        // The first starts today and no plan is waiting, but it was written after the second one began.
        var (_, client, token) = await BuyerAsync();
        var first = await StartOkAsync(client, token);
        var second = await StartOkAsync(client, token);
        Bank.Tell(first.Authority, GatewayPaymentState.Paid);
        Bank.Tell(second.Authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, first.Authority);
        await ReturnAsync(client, second.Authority);

        (await RowAsync(first.Id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        await ShouldBeLeftUnverifiedAsync(second.Id, second.Authority);
        (await PlansAsync()).ShouldHaveSingleItem();
        (await PaymentsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Return_BoughtOneAfterAnotherOnPurpose_EachWaitsForTheOneBefore()
    {
        var (_, client, token) = await BuyerAsync();

        for (var i = 0; i < 1 + OnlinePayment.MaxWaitingPlans; i++)
        {
            var (id, authority) = await StartOkAsync(client, token);
            Bank.Tell(authority, GatewayPaymentState.Paid);
            await ReturnAsync(client, authority);
            (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        }

        var plans = await PlansAsync();
        plans.Count.ShouldBe(4);
        plans.Zip(plans.Skip(1)).ShouldAllBe(pair => pair.Second.StartDate == pair.First.EndDate.AddDays(1));
        using var oneMore = await StartAsync(client, token);
        await ShouldFailAsync(oneMore, HttpStatusCode.UnprocessableEntity, "OnlinePayments.TooManyPlansWaiting");
    }

    [Fact]
    public async Task Return_PaidAfterTheDeskSoldAndCancelledAPlan_IsTaken()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var (id, authority) = await StartOkAsync(client, token);
        var planId = await SellAtTheDeskAsync(desk, deskToken, member.Id);
        using (var cancelled = await SendAsync(desk, deskToken, HttpMethod.Post, $"/api/subscriptions/{planId}/cancel", new { reason = "اشتباه" }))
        {
            cancelled.IsSuccessStatusCode.ShouldBeTrue(await cancelled.Content.ReadAsStringAsync(Ct));
        }

        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).Count(plan => plan.CancelledAt is null).ShouldBe(1);
    }

    [Fact]
    public async Task Return_PaidAfterTheDeskSoldASingleVisit_IsTaken()
    {
        // One day for one visit, not a plan in between (§17).
        await TestPlans.SetPricesAsync(Fixture, singleVisitPrice: 150_000m);
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        var (id, authority) = await StartOkAsync(client, token);
        using (var sold = await SendAsync(desk, deskToken, HttpMethod.Post, $"/api/members/{member.Id}/subscriptions/single-visit"))
        {
            sold.IsSuccessStatusCode.ShouldBeTrue(await sold.Content.ReadAsStringAsync(Ct));
        }

        Bank.Tell(authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, authority);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).Count(plan => !plan.IsSingleSession).ShouldBe(1);
    }

    [Fact]
    public async Task Return_PaidWhileAnEarlierOneIsBeingVerified_IsNotVerified()
    {
        // Both started before either was paid, so the start could not refuse the second one.
        var (_, client, token) = await BuyerAsync();
        var first = await StartOkAsync(client, token);
        var second = await StartOkAsync(client, token);
        await AcceptedAndUnheardAsync(first.Id);
        Bank.Tell(first.Authority, GatewayPaymentState.Verified);
        Bank.Tell(second.Authority, GatewayPaymentState.Paid);

        await ReturnAsync(client, second.Authority);
        await ReturnAsync(client, first.Authority);

        await ShouldBeLeftUnverifiedAsync(second.Id, second.Authority);
        (await RowAsync(first.Id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    private async Task ShouldBeLeftUnverifiedAsync(Guid id, string authority)
    {
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.NotAccepted);

        // Still «paid» at the bank, not «verified»: that is what sends the money back.
        (await Bank.AskAsync(authority, Ct)).ShouldBe(GatewayPaymentState.Paid);
    }

    // ---- Reading it ----

    [Fact]
    public async Task Get_AnotherMembersPurchase_IsNotFound()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        await AddMemberAsync("+989131234567");
        var otherToken = await SignInAsync(client, "+989131234567");

        using var response = await SendAsync(client, otherToken, HttpMethod.Get, $"{PurchasesPath}/{id}");

        await ShouldFailAsync(response, HttpStatusCode.NotFound, "OnlinePayments.NotFound");
    }
}
