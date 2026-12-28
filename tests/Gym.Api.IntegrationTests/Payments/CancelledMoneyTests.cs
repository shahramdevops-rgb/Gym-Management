using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Attendances;
using Gym.Application.Cafe;
using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.History.ListPayments;
using Gym.Application.History.PaymentTotals;
using Gym.Application.Members.GetMemberDebt;
using Gym.Application.Payments;
using Gym.Application.Payments.PreviewCancel;
using Gym.Application.Payments.SettleMemberDebt;
using Gym.Application.Reports;
using Gym.Application.Reports.GetFinancialReport;
using Gym.Application.ServiceCharges;
using Gym.Application.Subscriptions;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// What is cancelled goes to its member's wallet, and money that never came is undone instead
/// (BUSINESS_RULES.md §18 <i>What is cancelled goes to the wallet first</i>, roadmap 18.11).
/// </summary>
/// <remarks>
/// The wallet's switch stays off throughout and it has no limits: neither is asked for money a cancel
/// returns. What was paid at the gateway is in <see cref="OnlinePayments.PayDebtInAppTests"/>, and each
/// cancel's own rules are in the tests of what it cancels.
/// </remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class CancelledMoneyTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const decimal PlanPrice = 900_000m;

    private const decimal CardioPrice = 50_000m;

    private const decimal OrderPrice = 30_000m;

    private static int _suffix;

    // ---- Where the money goes ----

    [Fact]
    public async Task Cancel_EachThingAMemberPaidFor_PutsItOnTheirWallet()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var visitPlan = await SellPlanAsync(desk, member.Id);
        var cardio = await CardioAsync(desk, member.Id);
        var order = await OrderAsync(desk, member.Id);
        var queued = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "service-charges", cardio.Id, CardioPrice, "Cash");
        await PayAsync(desk, "cafe/orders", order.Id, OrderPrice, "Card");
        await PayAsync(desk, "subscriptions", queued.Id, 400_000m, "BankTransfer");

        await CancelAsync(desk, $"/api/service-charges/{cardio.Id}/void");
        await CancelAsync(desk, $"/api/cafe/orders/{order.Id}/cancel");
        await CancelAsync(desk, $"/api/subscriptions/{queued.Id}/cancel");

        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(CardioPrice + OrderPrice + 400_000m);
        (await RefundsAsync()).Select(refund => (refund.ArrivedBy, refund.Amount, refund.Reason)).ShouldBe(
            [
                (PaymentMethod.Cash, CardioPrice, "انصراف"),
                (PaymentMethod.Card, OrderPrice, "انصراف"),
                (PaymentMethod.BankTransfer, 400_000m, "انصراف"),
            ],
            ignoreOrder: true);
        // It pays no debt by itself, unlike a charge: the plan they came in on is owed as before.
        (await DebtAsync(desk, member.Id)).Items.ShouldHaveSingleItem().Id.ShouldBe(visitPlan.Id);
    }

    [Fact]
    public async Task Cancel_WhatHasNoWallet_GoesBackTheWayItCame()
    {
        var desk = await DeskAsync(Roles.Staff);
        var walkIn = await OrderAsync(desk, memberId: null, paidBy: "Cash");
        var guest = await TestGuests.CheckInOkAsync(desk.Client, desk.Token, lockerNumber: 20);
        var ofGuest = await SendOkAsync<ServiceChargeResponse>(
            desk, HttpMethod.Post, $"/api/attendance/{guest.Id}/service-charges", new { kind = "Cardio", amount = CardioPrice });
        await PayAsync(desk, "service-charges", ofGuest.Id, CardioPrice, "Card");
        // A member's own, but someone else's money (§12).
        var member = await AddMemberAsync();
        await SellPlanAsync(desk, member.Id);
        var visit = await TestLockers.CheckInOkAsync(desk.Client, desk.Token, member.Id);
        var analysis = await SendOkAsync<ServiceChargeResponse>(
            desk, HttpMethod.Post, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Analysis", amount = 80_000m });
        await PayAsync(desk, "service-charges", analysis.Id, 80_000m, "BankTransfer");

        await CancelAsync(desk, $"/api/cafe/orders/{walkIn.Id}/cancel");
        await CancelAsync(desk, $"/api/service-charges/{ofGuest.Id}/void");
        await CancelAsync(desk, $"/api/service-charges/{analysis.Id}/void");

        var refunds = await RefundsAsync();
        refunds.ShouldAllBe(refund => refund.WalletMemberId == null && refund.ArrivedBy == null);
        refunds.Select(refund => (refund.Method, refund.Amount)).ShouldBe(
            [(PaymentMethod.Cash, OrderPrice), (PaymentMethod.Card, CardioPrice), (PaymentMethod.BankTransfer, 80_000m)],
            ignoreOrder: true);
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task CancelPreview_SaysWhereTheMoneyWouldGo()
    {
        var desk = await DeskAsync(Roles.Staff);
        var member = await AddMemberAsync();
        await SellPlanAsync(desk, member.Id);
        var cardio = await CardioAsync(desk, member.Id);
        var order = await OrderAsync(desk, member.Id);
        await PayAsync(desk, "service-charges", cardio.Id, 10_000m, "Card");
        await SettleAsync(desk, member.Id, 60_000m, "Cash", cardio.Id, order.Id);
        var walkIn = await OrderAsync(desk, memberId: null, paidBy: "Cash");
        var unpaid = await OrderAsync(desk, member.Id);

        var ofCardio = await PreviewAsync(desk, "ServiceCharge", cardio.Id);
        var ofWalkIn = await PreviewAsync(desk, "CafeOrder", walkIn.Id);
        var ofUnpaid = await PreviewAsync(desk, "CafeOrder", unpaid.Id);
        using var unknown = await SendAsync(desk, HttpMethod.Get, PreviewPath("Subscription", cardio.Id));

        // The cafe is settled first (§5), so 30,000 of the 60,000 went to the هوازی.
        (ofCardio.ToWallet, ofCardio.GivenBack, ofCardio.TakenAtTheDesk).ShouldBe((40_000m, 0m, 40_000m));
        var together = ofCardio.PaidTogether.ShouldHaveSingleItem();
        (together.TargetKind, together.Amount).ShouldBe((PaymentTargetKind.CafeOrder, OrderPrice));
        (ofWalkIn.ToWallet, ofWalkIn.GivenBack, ofWalkIn.TakenAtTheDesk).ShouldBe((0m, OrderPrice, 0m));
        (ofUnpaid.ToWallet, ofUnpaid.GivenBack, ofUnpaid.TakenAtTheDesk).ShouldBe((0m, 0m, 0m));
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unknown.ReadErrorCodeAsync()).ShouldBe("Payments.TargetNotFound");
    }

    [Fact]
    public async Task Figures_OfACancelledPlan_KeepTheMoneyUntilItIsGivenBack()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "subscriptions", plan.Id, PlanPrice, "Cash");
        var before = (await FinancialAsync(desk)).ByStaff.ShouldHaveSingleItem();

        await CancelAsync(desk, $"/api/subscriptions/{plan.Id}/cancel");

        var cancelled = await FinancialAsync(desk);
        var received = new MoneyFlowResponse(PlanPrice, 0m, PlanPrice);
        cancelled.Revenue.ShouldBe(received);
        cancelled.ByMethod.Single(row => row.Method == PaymentMethod.Cash).Money.ShouldBe(received);
        cancelled.ByStaff.ShouldHaveSingleItem().ShouldBe(before);
        MoneyOf(cancelled, RevenueSource.Membership).ShouldBe(new MoneyFlowResponse(PlanPrice, PlanPrice, 0m));
        cancelled.BySource.Single(row => row.Source == RevenueSource.Membership).FromWallet.ShouldBe(0m);
        MoneyOf(cancelled, RevenueSource.WalletCharge).ShouldBe(received);
        (await TotalsAsync(desk)).ShouldBe(new PaymentTotalsResponse(PlanPrice, 0m, PlanPrice, FromWallet: 0m, ToWallet: PlanPrice));

        // Part of it in cash, on whatever day: only then does it leave the gym.
        using var givenBack = await GiveBackAsync(desk, member.Id, 300_000m, "Cash");
        givenBack.StatusCode.ShouldBe(HttpStatusCode.Created);

        var left = new MoneyFlowResponse(PlanPrice, 300_000m, 600_000m);
        var after = await FinancialAsync(desk);
        after.Revenue.ShouldBe(left);
        MoneyOf(after, RevenueSource.WalletCharge).ShouldBe(left);
        MoneyOf(after, RevenueSource.Membership).Net.ShouldBe(0m);
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(600_000m);
    }

    // ---- «این پول دریافت نشده بود», in the form of a cancel ----

    [Fact]
    public async Task Cancel_WhoseMoneyNeverCame_TakesItOffAndPutsNothingOnTheWallet()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "subscriptions", plan.Id, 500_000m, "Card");
        await PayAsync(desk, "subscriptions", plan.Id, 400_000m, "Cash");

        await CancelAsync(desk, $"/api/subscriptions/{plan.Id}/cancel", neverReceived: PlanPrice);

        var refunds = await RefundsAsync();
        refunds.Select(refund => (refund.Method, refund.Amount, refund.WalletMemberId)).ShouldBe(
            [(PaymentMethod.Card, 500_000m, null), (PaymentMethod.Cash, 400_000m, null)], ignoreOrder: true);
        refunds.ShouldAllBe(refund => refund.UndoesPaymentId != null);
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(0m);
        (await FinancialAsync(desk)).Revenue.ShouldBe(new MoneyFlowResponse(PlanPrice, PlanPrice, 0m));
    }

    [Fact]
    public async Task Cancel_WhoseMoneyNeverCame_StillReturnsWhatTheWalletPaid()
    {
        var desk = await DeskAsync(Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(desk.Client, desk.Token, member.Id, 200_000m);
        var plan = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "subscriptions", plan.Id, 200_000m, "Wallet");
        await PayAsync(desk, "subscriptions", plan.Id, 700_000m, "Cash");

        await CancelAsync(desk, $"/api/subscriptions/{plan.Id}/cancel", neverReceived: 700_000m);

        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(200_000m);
        (await RefundsAsync()).Select(refund => (refund.Method, refund.Amount, Undoes: refund.UndoesPaymentId != null)).ShouldBe(
            [(PaymentMethod.Wallet, 200_000m, false), (PaymentMethod.Cash, 700_000m, true)], ignoreOrder: true);
    }

    [Fact]
    public async Task Void_WhoseSettlementNeverCame_LeavesTheOthersOwedAgain()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var cardio = await CardioAsync(desk, member.Id);
        var order = await OrderAsync(desk, member.Id);
        await SettleAsync(desk, member.Id, CardioPrice + OrderPrice, "Cash", cardio.Id, order.Id);

        await CancelAsync(desk, $"/api/service-charges/{cardio.Id}/void", neverReceived: CardioPrice + OrderPrice);

        var debt = await DebtAsync(desk, member.Id);
        debt.Items.Select(item => (item.Id, item.Outstanding)).ShouldBe([(plan.Id, PlanPrice), (order.Id, OrderPrice)], ignoreOrder: true);
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(0m);
        (await FinancialAsync(desk)).Revenue.Net.ShouldBe(0m);
    }

    [Theory]
    [InlineData("service-charges", "void")]
    [InlineData("cafe/orders", "cancel")]
    public async Task Cancel_StaffSayingTheMoneyNeverCame_IsRefusedAndCancelsNothing(string kind, string verb)
    {
        var desk = await DeskAsync(Roles.Staff);
        var member = await AddMemberAsync();
        await SellPlanAsync(desk, member.Id);
        var id = kind == "cafe/orders" ? (await OrderAsync(desk, member.Id)).Id : (await CardioAsync(desk, member.Id)).Id;
        await PayAsync(desk, kind, id, 20_000m, "Cash");

        using var refused = await SendAsync(
            desk, HttpMethod.Post, $"/api/{kind}/{id}/{verb}", new { reason = "انصراف", neverReceivedAmount = 20_000m });

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await refused.ReadErrorCodeAsync()).ShouldBe("Payments.OnlyTheOwnerUndoes");
        (await RefundsAsync()).ShouldBeEmpty();
        (await PreviewAsync(desk, kind == "cafe/orders" ? "CafeOrder" : "ServiceCharge", id)).ToWallet.ShouldBe(20_000m);
    }

    [Fact]
    public async Task Cancel_MoneyEnteredAfterTheFormWasRead_IsRefusedAndUndoesNothing()
    {
        // The Owner read 100,000 on the form; the desk took 40,000 more before they pressed.
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "subscriptions", plan.Id, 100_000m, "Cash");
        var shown = (await PreviewAsync(desk, "Subscription", plan.Id)).ToUndo;
        await PayAsync(desk, "subscriptions", plan.Id, 40_000m, "Cash");

        using var refused = await SendAsync(
            desk, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف", neverReceivedAmount = shown });

        shown.ShouldBe(100_000m);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.ReadErrorCodeAsync()).ShouldBe("Payments.HandoverChanged");
        (await RefundsAsync()).ShouldBeEmpty();
        (await SendOkAsync<SubscriptionResponse>(desk, HttpMethod.Get, $"/api/subscriptions/{plan.Id}")).CancelledAt.ShouldBeNull();
    }

    [Fact]
    public async Task Cancel_OneOfASettlement_IsSaidWhenTheRestTurnsOutNeverToHaveCome()
    {
        // Its part is on the wallet already and no longer stands, so undoing the rest leaves it there: the
        // Owner is told, and takes it off the wallet (§18 Money back).
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        await SellPlanAsync(desk, member.Id);
        var cardio = await CardioAsync(desk, member.Id);
        var order = await OrderAsync(desk, member.Id);
        await SettleAsync(desk, member.Id, CardioPrice + OrderPrice, "Cash", cardio.Id, order.Id);
        await CancelAsync(desk, $"/api/service-charges/{cardio.Id}/void");
        var ofOrder = (await HistoryAsync(desk)).Single(row => row.CanBeUndone);

        var preview = await PreviewAsync(desk, "CafeOrder", order.Id);
        var handover = await SendOkAsync<HandoverResponse>(desk, HttpMethod.Get, $"/api/payments/{ofOrder.Id}/handover");
        var undone = await SendOkAsync<HandoverResponse>(desk, HttpMethod.Post, UndoPath(ofOrder.Id), NeverCame(OrderPrice));

        (preview.ToUndo, preview.AlreadyOnWallet).ShouldBe((OrderPrice, CardioPrice));
        (handover.Amount, handover.AlreadyOnWallet).ShouldBe((OrderPrice, CardioPrice));
        (undone.Amount, undone.AlreadyOnWallet).ShouldBe((OrderPrice, CardioPrice));
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(CardioPrice);
    }

    // ---- «این پول دریافت نشده بود», one payment alone ----

    [Fact]
    public async Task Undo_APaymentOfAPlanInUse_LeavesThePlanAndItsPriceOwed()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var paid = await PayAsync(desk, "subscriptions", plan.Id, PlanPrice, "Card");
        await TestLockers.CheckInOkAsync(desk.Client, desk.Token, member.Id);

        var handover = await SendOkAsync<HandoverResponse>(desk, HttpMethod.Get, $"/api/payments/{paid.Id}/handover");
        var undone = await SendOkAsync<HandoverResponse>(desk, HttpMethod.Post, UndoPath(paid.Id), NeverCame(PlanPrice));

        var item = handover.Items.ShouldHaveSingleItem();
        (handover.Amount, item.PaymentId, item.TargetKind).ShouldBe((PlanPrice, paid.Id, PaymentTargetKind.Subscription));
        item.SubscriptionPlan.ShouldNotBeNull().TotalSessions.ShouldBe(plan.TotalSessions);
        undone.Amount.ShouldBe(PlanPrice);
        (await DebtAsync(desk, member.Id)).Total.ShouldBe(PlanPrice);
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(0m);
        (await FinancialAsync(desk)).ByMethod.Single(row => row.Method == PaymentMethod.Card).Money
            .ShouldBe(new MoneyFlowResponse(PlanPrice, PlanPrice, 0m));
        var after = await SendOkAsync<SubscriptionResponse>(desk, HttpMethod.Get, $"/api/subscriptions/{plan.Id}");
        (after.UsedSessions, after.CancelledAt, after.PaymentStatus).ShouldBe((1, null, PaymentStatus.Unpaid));
    }

    [Fact]
    public async Task Undo_OneOfASettlement_UndoesAllOfItAndBothListsSaySo()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        await SellPlanAsync(desk, member.Id);
        var cardio = await CardioAsync(desk, member.Id);
        var order = await OrderAsync(desk, member.Id);
        await SettleAsync(desk, member.Id, CardioPrice + OrderPrice, "Cash", cardio.Id, order.Id);
        var before = await HistoryAsync(desk);
        before.ShouldAllBe(row => row.CanBeUndone && !row.NeverReceived);

        var undone = await SendOkAsync<HandoverResponse>(desk, HttpMethod.Post, UndoPath(before[0].Id), NeverCame(CardioPrice + OrderPrice));

        (undone.Amount, undone.Items.Count).ShouldBe((CardioPrice + OrderPrice, 2));
        (await PreviewAsync(desk, "CafeOrder", order.Id)).ToWallet.ShouldBe(0m);
        var after = await HistoryAsync(desk);
        after.Count.ShouldBe(4);
        after.ShouldAllBe(row => row.NeverReceived && !row.CanBeUndone);
        var ofMember = await SendOkAsync<PagedResponse<PaymentHistoryResponse>>(
            desk, HttpMethod.Get, $"/api/members/{member.Id}/payments?Page=1&PageSize=10");
        ofMember.Items.ShouldAllBe(row => row.NeverReceived && !row.CanBeUndone);
        (await TotalsAsync(desk)).Net.ShouldBe(0m);
    }

    [Fact]
    public async Task Undo_AnotherAmountThanTheOwnerRead_IsRefusedAndUndoesNothing()
    {
        // They read the whole settlement; one of its things was cancelled before they pressed.
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        await SellPlanAsync(desk, member.Id);
        var cardio = await CardioAsync(desk, member.Id);
        var order = await OrderAsync(desk, member.Id);
        await SettleAsync(desk, member.Id, CardioPrice + OrderPrice, "Cash", cardio.Id, order.Id);
        await CancelAsync(desk, $"/api/service-charges/{cardio.Id}/void");
        var ofOrder = (await HistoryAsync(desk)).Single(row => row.CanBeUndone);

        await ShouldFailAsync(
            desk, UndoPath(ofOrder.Id), HttpStatusCode.Conflict, "Payments.HandoverChanged", NeverCame(CardioPrice + OrderPrice));

        (await RefundsAsync()).ShouldHaveSingleItem().UndoesPaymentId.ShouldBeNull();
    }

    [Fact]
    public async Task Undo_ManyAtOnce_UndoesItOnce()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var paid = await PayAsync(desk, "subscriptions", plan.Id, PlanPrice, "Cash");

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(desk, HttpMethod.Post, UndoPath(paid.Id), NeverCame(PlanPrice))));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.OK))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await refused.ReadErrorCodeAsync()).ShouldBe("Payments.NoLongerStands");
        }

        (await RefundsAsync()).ShouldHaveSingleItem().Amount.ShouldBe(PlanPrice);
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Undo_AndTheCancelAtOnce_NeverTakeTheMoneyOffTwice()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var paid = await PayAsync(desk, "subscriptions", plan.Id, PlanPrice, "Cash");

        var answers = await Task.WhenAll(
            SendAsync(desk, HttpMethod.Post, UndoPath(paid.Id), NeverCame(PlanPrice)),
            SendAsync(desk, HttpMethod.Post, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "انصراف" }));

        // Whichever came first: one row takes it off the plan, to nowhere or to the wallet.
        var refund = (await RefundsAsync()).ShouldHaveSingleItem();
        refund.Amount.ShouldBe(PlanPrice);
        (await TestWallets.BalanceAsync(desk.Client, desk.Token, member.Id)).ShouldBe(refund.UndoesPaymentId is null ? PlanPrice : 0m);
        answers[1].StatusCode.ShouldBe(HttpStatusCode.OK);
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Undo_WhatDoesNotStand_IsRefused()
    {
        var desk = await DeskAsync(Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var cancelled = await PayAsync(desk, "subscriptions", plan.Id, 100_000m, "Cash");
        await CancelAsync(desk, $"/api/subscriptions/{plan.Id}/cancel");
        var another = await SellPlanAsync(desk, member.Id);
        var fromWallet = await PayAsync(desk, "subscriptions", another.Id, 100_000m, "Wallet");
        var charge = await TestWallets.ChargeOkAsync(desk.Client, desk.Token, (await AddMemberAsync()).Id, 50_000m);
        await OrderAsync(desk, memberId: null, paidBy: "Cash");
        var walkIn = (await HistoryAsync(desk)).Single(row => row.MemberId is null);

        await ShouldFailAsync(desk, UndoPath(cancelled.Id), HttpStatusCode.Conflict, "Payments.NoLongerStands");
        await ShouldFailAsync(desk, UndoPath(fromWallet.Id), HttpStatusCode.UnprocessableEntity, "Payments.CannotBeUndone");
        await ShouldFailAsync(desk, UndoPath(charge.PaymentId), HttpStatusCode.UnprocessableEntity, "Payments.CannotBeUndone");
        await ShouldFailAsync(desk, UndoPath(walkIn.Id), HttpStatusCode.UnprocessableEntity, "Payments.CannotBeUndone");
        await ShouldFailAsync(desk, UndoPath(Guid.CreateVersion7()), HttpStatusCode.NotFound, "Payments.NotFound");
        using var noReason = await SendAsync(desk, HttpMethod.Post, UndoPath(cancelled.Id), new { reason = "  ", amount = 100_000m });
        noReason.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await HistoryAsync(desk)).ShouldAllBe(row => !row.CanBeUndone);
    }

    [Fact]
    public async Task UndoAndItsHandover_ByStaff_AreForbidden()
    {
        var desk = await DeskAsync(Roles.Staff);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var paid = await PayAsync(desk, "subscriptions", plan.Id, 100_000m, "Cash");

        using var undo = await SendAsync(desk, HttpMethod.Post, UndoPath(paid.Id), NeverCame(100_000m));
        using var handover = await SendAsync(desk, HttpMethod.Get, $"/api/payments/{paid.Id}/handover");

        undo.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        handover.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RefundsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task GiveBack_NoticedAfterTheCancel_LeavesByTheMethodItWasEnteredWith()
    {
        // On a wallet charged online too, where money leaves by bank transfer only: the cancelled plan's cash
        // counts with what the desk took, so the mistake can still be put right (§18 Money back).
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "subscriptions", plan.Id, 100_000m, "Cash");
        await CancelAsync(desk, $"/api/subscriptions/{plan.Id}/cancel");
        await SaveAsync(Payment.RegisterOnlineWalletCharge(member.Id, 500_000m, "201", DateTimeOffset.UtcNow, Guid.CreateVersion7()).Value);

        using var plain = await GiveBackAsync(desk, member.Id, 100_000m, "Cash");
        using var tooMuch = await GiveBackAsync(desk, member.Id, 100_001m, "Cash", isMistake: true);
        using var mistake = await GiveBackAsync(desk, member.Id, 100_000m, "Cash", isMistake: true);

        (await plain.ReadErrorCodeAsync()).ShouldBe("Wallet.BankTransferOnly");
        (await tooMuch.ReadErrorCodeAsync()).ShouldBe("Wallet.MoreThanTheDeskTook");
        mistake.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    // ---- The database's own guards ----

    [Theory]
    [InlineData("UPDATE payments SET arrived_by = 'Cash' WHERE kind = 'Payment'", "ck_payments_arrived_by")]
    [InlineData("UPDATE payments SET arrived_by = 'Wallet' WHERE arrived_by IS NOT NULL", "ck_payments_arrived_by")]
    [InlineData("UPDATE payments SET undoes_payment_id = id WHERE method = 'Wallet'", "ck_payments_undoes")]
    [InlineData("UPDATE payments SET method = 'Online', wallet_member_id = NULL, arrived_by = NULL WHERE kind = 'Refund'", "ck_payments_no_refund_online")]
    public async Task Database_ABrokenRow_IsRefused(string sql, string constraint)
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        await PayAsync(desk, "subscriptions", plan.Id, 100_000m, "Cash");
        await CancelAsync(desk, $"/api/subscriptions/{plan.Id}/cancel");

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(sql));

        exception.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task Database_OnePaymentUndoneTwice_IsRefused()
    {
        var desk = await DeskAsync(Roles.Owner);
        var member = await AddMemberAsync();
        var plan = await SellPlanAsync(desk, member.Id);
        var paid = await PayAsync(desk, "subscriptions", plan.Id, 100_000m, "Cash");
        await SendOkAsync<HandoverResponse>(desk, HttpMethod.Post, UndoPath(paid.Id), NeverCame(100_000m));

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(
            """
            INSERT INTO payments (id, subscription_id, kind, amount, method, paid_at, received_by_user_id, reason, undoes_payment_id, created_at)
            SELECT gen_random_uuid(), subscription_id, kind, amount, method, paid_at, received_by_user_id, reason, undoes_payment_id, now()
            FROM payments WHERE undoes_payment_id IS NOT NULL
            """));

        exception.ConstraintName.ShouldBe("ix_payments_undoes_payment_id");
    }

    // ---- Helpers ----

    /// <summary>What the box sends: the reason, and the whole amount the Owner read in it.</summary>
    private static object NeverCame(decimal amount) => new { reason = "پول نیامده بود", amount };

    private sealed record Desk(HttpClient Client, string Token);

    private static string UndoPath(Guid paymentId) => $"/api/payments/{paymentId}/undo";

    private static string PreviewPath(string kind, Guid id) => $"/api/payments/cancel-preview?TargetKind={kind}&TargetId={id}";

    private static MoneyFlowResponse MoneyOf(FinancialPeriodResponse period, RevenueSource source) =>
        period.BySource.Single(row => row.Source == source).Money;

    private async Task<Desk> DeskAsync(string role)
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "desk", role: role);
        var client = Fixture.CreateClient();

        return new Desk(client, await client.LoginForAccessTokenAsync("desk", TestUsers.Password));
    }

    private async Task<Member> AddMemberAsync()
    {
        var suffix = Interlocked.Increment(ref _suffix);
        var member = TestMembers.Seed($"عضو {suffix}", $"+98914{suffix:D7}");

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    /// <summary>A plan of ten sessions for <see cref="PlanPrice"/>, unpaid: the wallet is left alone, as in all these.</summary>
    private async Task<SubscriptionResponse> SellPlanAsync(Desk desk, Guid memberId)
    {
        var plan = await TestPlans.AddAsync(Fixture, price: PlanPrice);

        return await SendOkAsync<SubscriptionResponse>(
            desk, HttpMethod.Post, $"/api/members/{memberId}/subscriptions", plan.BodyLeavingWallet);
    }

    /// <summary>A هوازی on a new visit of a member who has a plan.</summary>
    private static async Task<ServiceChargeResponse> CardioAsync(Desk desk, Guid memberId)
    {
        var visit = await TestLockers.CheckInOkAsync(desk.Client, desk.Token, memberId);

        return await SendOkAsync<ServiceChargeResponse>(
            desk, HttpMethod.Post, $"/api/attendance/{visit.Id}/service-charges", new { kind = "Cardio", amount = CardioPrice, leaveWallet = true });
    }

    /// <summary>One of a new product; a walk-in's is paid at the till.</summary>
    private static async Task<CafeOrderResponse> OrderAsync(Desk desk, Guid? memberId, string? paidBy = null)
    {
        var suffix = Interlocked.Increment(ref _suffix);
        var category = await SendOkAsync<ProductCategoryResponse>(
            desk, HttpMethod.Post, "/api/cafe/categories", new { name = $"نوشیدنی {suffix}" });
        var product = await SendOkAsync<ProductResponse>(
            desk, HttpMethod.Post, "/api/cafe/products", new { name = $"آب {suffix}", categoryId = category.Id, price = OrderPrice });

        return await SendOkAsync<CafeOrderResponse>(desk, HttpMethod.Post, "/api/cafe/orders", new
        {
            memberId,
            items = new[] { new { productId = product.Id, quantity = 1 } },
            payment = paidBy is null ? null : new { amount = OrderPrice, method = paidBy },
            leaveWallet = true,
        });
    }

    private static Task<PaymentResponse> PayAsync(Desk desk, string kind, Guid id, decimal amount, string method) =>
        SendOkAsync<PaymentResponse>(desk, HttpMethod.Post, $"/api/{kind}/{id}/payments", new { amount, method });

    private static async Task SettleAsync(Desk desk, Guid memberId, decimal amount, string method, params Guid[] items)
    {
        var owed = (await DebtAsync(desk, memberId)).Items.Where(item => items.Contains(item.Id));

        await SendOkAsync<object>(desk, HttpMethod.Post, $"/api/members/{memberId}/settlements", new
        {
            amount,
            method,
            items = owed.Select(item => new { kind = item.Kind.ToString(), id = item.Id, outstanding = item.Outstanding }),
        });
    }

    /// <param name="neverReceived">All that the form said would be undone, when the Owner ticks that it never came.</param>
    private static async Task CancelAsync(Desk desk, string path, decimal? neverReceived = null)
    {
        using var response = await SendAsync(desk, HttpMethod.Post, path, new { reason = "انصراف", neverReceivedAmount = neverReceived });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
    }

    private static Task<HttpResponseMessage> GiveBackAsync(Desk desk, Guid memberId, decimal amount, string method, bool isMistake = false) =>
        SendAsync(desk, HttpMethod.Post, $"/api/members/{memberId}/wallet/withdrawals",
            new { amount, method, reason = "درخواست عضو", requestId = Guid.CreateVersion7(), isDeskMistake = isMistake });

    private static Task<CancelPreviewResponse> PreviewAsync(Desk desk, string kind, Guid id) =>
        SendOkAsync<CancelPreviewResponse>(desk, HttpMethod.Get, PreviewPath(kind, id));

    private static Task<MemberDebtResponse> DebtAsync(Desk desk, Guid memberId) =>
        SendOkAsync<MemberDebtResponse>(desk, HttpMethod.Get, $"/api/members/{memberId}/debt");

    private async Task<FinancialPeriodResponse> FinancialAsync(Desk desk) =>
        (await SendOkAsync<FinancialReportResponse>(desk, HttpMethod.Get, $"/api/reports/financial?{TodayRange()}")).Current;

    private Task<PaymentTotalsResponse> TotalsAsync(Desk desk) =>
        SendOkAsync<PaymentTotalsResponse>(desk, HttpMethod.Get, $"/api/payments/totals?{TodayRange()}");

    private async Task<IReadOnlyList<HistoryPaymentResponse>> HistoryAsync(Desk desk) =>
        (await SendOkAsync<PagedResponse<HistoryPaymentResponse>>(
            desk, HttpMethod.Get, $"/api/payments?{TodayRange()}&Page=1&PageSize=20")).Items;

    private string TodayRange()
    {
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return $"From={today}&To={today}";
    }

    private async Task<List<Payment>> RefundsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .Where(payment => payment.Kind == PaymentKind.Refund)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task SaveAsync(Payment payment)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Payments.Add(payment);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ShouldFailAsync(Desk desk, string path, HttpStatusCode status, string code, object? body = null)
    {
        using var response = await SendAsync(desk, HttpMethod.Post, path, body ?? NeverCame(100_000m));

        response.StatusCode.ShouldBe(status, code);
        (await response.ReadErrorCodeAsync()).ShouldBe(code);
    }

    private static async Task<T> SendOkAsync<T>(Desk desk, HttpMethod method, string path, object? body = null)
        where T : class
    {
        using var response = await SendAsync(desk, method, path, body);
        response.IsSuccessStatusCode.ShouldBeTrue(
            $"{path} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");

        return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    private static Task<HttpResponseMessage> SendAsync(Desk desk, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return desk.Client.SendAsync(request.WithBearer(desk.Token), TestContext.Current.CancellationToken);
    }
}
