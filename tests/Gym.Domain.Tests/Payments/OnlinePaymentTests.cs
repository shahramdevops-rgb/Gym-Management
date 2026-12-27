using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

namespace Gym.Domain.Tests.Payments;

/// <summary>One attempt to pay online, for a plan, a debt or a wallet (BUSINESS_RULES.md §17, §18).</summary>
public sealed class OnlinePaymentTests
{
    private const string Authority = "A00000000000000000000000000001234567";

    private static readonly Guid MemberId = Guid.CreateVersion7();
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = StartedAt.AddMinutes(5);

    // ---- Starting ----

    [Fact]
    public void StartPlan_TwelveSessions_FixesThePlansPrice()
    {
        var payment = OnlinePayment.StartPlan(MemberId, 12, 150_000m, StartedAt).Value;

        payment.MemberId.ShouldBe(MemberId);
        payment.SessionCount.ShouldBe(12);
        payment.SessionPrice.ShouldBe(150_000m);
        payment.Amount.ShouldBe(1_800_000m);
        payment.Status.ShouldBe(OnlinePaymentStatus.Open);
        payment.StartedAt.ShouldBe(StartedAt);
        payment.Authority.ShouldBeNull();
        payment.PaymentId.ShouldBeNull();
        payment.SettledAt.ShouldBeNull();
    }

    [Fact]
    public void StartPlan_SessionsOutsideFiveToThirty_FailsAsAtTheDesk()
    {
        OnlinePayment.StartPlan(MemberId, 4, 150_000m, StartedAt).Error.ShouldBe(SubscriptionErrors.SessionCountTooLow);
        OnlinePayment.StartPlan(MemberId, 31, 150_000m, StartedAt).Error.ShouldBe(SubscriptionErrors.SessionCountTooHigh);
    }

    [Theory]
    [InlineData(5, "0")]
    [InlineData(5, "199.9")]
    [InlineData(20, "5000000.1")]
    [InlineData(5, "150000.01")]
    public void StartPlan_AmountTheGatewayCannotTake_FailsWithAmountNotPayable(int sessions, string sessionPrice)
    {
        // Free, under 1,000 Toman, over 100,000,000 Toman, and not a whole number of Rials.
        var price = decimal.Parse(sessionPrice, System.Globalization.CultureInfo.InvariantCulture);

        OnlinePayment.StartPlan(MemberId, sessions, price, StartedAt).Error.ShouldBe(OnlinePaymentErrors.AmountNotPayable);
    }

    [Theory]
    [InlineData(5, "200")]
    [InlineData(20, "5000000")]
    [InlineData(5, "150000.02")]
    public void StartPlan_AmountAtTheGatewaysLimits_Starts(int sessions, string sessionPrice)
    {
        // 1,000 and 100,000,000 Toman exactly, and 750,000.1 Toman, which is a whole number of Rials.
        var price = decimal.Parse(sessionPrice, System.Globalization.CultureInfo.InvariantCulture);

        OnlinePayment.StartPlan(MemberId, sessions, price, StartedAt).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void StartWalletCharge_AnAmount_IsOfNoPlan()
    {
        var charge = OnlinePayment.StartWalletCharge(MemberId, 500_000m, StartedAt).Value;

        charge.Purpose.ShouldBe(OnlinePaymentPurpose.WalletCharge);
        charge.MemberId.ShouldBe(MemberId);
        charge.Amount.ShouldBe(500_000m);
        charge.SessionCount.ShouldBeNull();
        charge.SessionPrice.ShouldBeNull();
        charge.Status.ShouldBe(OnlinePaymentStatus.Open);
        charge.Items.ShouldBeEmpty();
        AtTheBank().Purpose.ShouldBe(OnlinePaymentPurpose.Plan);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("999.9")]
    [InlineData("100000000.1")]
    [InlineData("5000.01")]
    public void StartWalletCharge_AmountTheGatewayCannotTake_FailsWithAmountNotPayable(string amount) =>
        OnlinePayment.StartWalletCharge(MemberId, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), StartedAt)
            .Error.ShouldBe(OnlinePaymentErrors.AmountNotPayable);

    [Fact]
    public void StartDebt_SeveralItems_IsAllOfThemAddedUp()
    {
        SettlementItem plan = new(PaymentTargetKind.Subscription, Guid.CreateVersion7(), new DateOnly(2026, 12, 1), 900_000m);
        SettlementItem cafe = new(PaymentTargetKind.CafeOrder, Guid.CreateVersion7(), new DateOnly(2026, 12, 1), 140_000m);
        SettlementItem aerobic = new(PaymentTargetKind.ServiceCharge, Guid.CreateVersion7(), new DateOnly(2026, 12, 1), 50_000m);

        var debt = OnlinePayment.StartDebt(MemberId, [plan, cafe, aerobic], StartedAt).Value;

        (debt.Purpose, debt.MemberId, debt.Amount, debt.Status).ShouldBe(
            (OnlinePaymentPurpose.Debt, MemberId, 1_090_000m, OnlinePaymentStatus.Open));
        (debt.SessionCount, debt.SessionPrice, debt.DiscountAmount).ShouldBe((null, null, 0m));
        debt.Items.Select(item => (item.Kind, item.ItemId, item.Amount)).ShouldBe(
        [
            (PaymentTargetKind.Subscription, plan.Id, 900_000m),
            (PaymentTargetKind.CafeOrder, cafe.Id, 140_000m),
            (PaymentTargetKind.ServiceCharge, aerobic.Id, 50_000m),
        ]);
        debt.Items.ShouldAllBe(item => item.OnlinePaymentId == debt.Id);
    }

    [Fact]
    public void StartDebt_NothingOrLessThanTheGatewayTakes_Fails()
    {
        SettlementItem small = new(PaymentTargetKind.CafeOrder, Guid.CreateVersion7(), new DateOnly(2026, 12, 1), 999m);

        OnlinePayment.StartDebt(MemberId, [], StartedAt).Error.ShouldBe(SettlementErrors.NoItems);
        OnlinePayment.StartDebt(MemberId, [small], StartedAt).Error.ShouldBe(OnlinePaymentErrors.AmountNotPayable);
    }

    [Fact]
    public void SendToBank_ASecondTime_Throws()
    {
        var payment = AtTheBank();

        payment.Authority.ShouldBe(Authority);
        Should.Throw<InvalidOperationException>(() => payment.SendToBank("another"));
    }

    // ---- The gym's yes to the money ----

    [Fact]
    public void Accept_AnOpenOne_StaysOpenAndKeepsTheFirstMoment()
    {
        var payment = AtTheBank();

        payment.Accept(Later);
        payment.Accept(Later.AddMinutes(2));

        payment.Status.ShouldBe(OnlinePaymentStatus.Open);
        payment.AcceptedAt.ShouldBe(Later);
    }

    [Fact]
    public void Accept_AFailedOnePaidOnASecondTry_OpensItAgain()
    {
        var payment = AtTheBank();
        payment.MarkFailed(Later);

        payment.Accept(Later.AddMinutes(1));

        payment.Status.ShouldBe(OnlinePaymentStatus.Open);
        payment.SettledAt.ShouldBeNull();
        payment.AcceptedAt.ShouldBe(Later.AddMinutes(1));
    }

    [Fact]
    public void Accept_APaidOrNotAcceptedOne_Throws()
    {
        var paid = AtTheBank();
        paid.MarkPaid(Guid.CreateVersion7(), "201", null, Later);
        var notAccepted = AtTheBank();
        notAccepted.MarkNotAccepted(Later);

        Should.Throw<InvalidOperationException>(() => paid.Accept(Later));
        Should.Throw<InvalidOperationException>(() => notAccepted.Accept(Later));
    }

    [Fact]
    public void MarkNotAccepted_AfterTheGymSaidYes_ChangesNothing()
    {
        // The verification may already be with the gateway: the money may be the gym's.
        var payment = AtTheBank();
        payment.Accept(Later);

        payment.MarkNotAccepted(Later.AddMinutes(1));

        payment.Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public void MarkFailed_AfterTheGymSaidYes_ForgetsTheYes()
    {
        var payment = AtTheBank();
        payment.Accept(Later);

        payment.MarkFailed(Later.AddMinutes(1));

        payment.Status.ShouldBe(OnlinePaymentStatus.Failed);
        payment.AcceptedAt.ShouldBeNull();
    }

    // ---- What became of it ----

    [Fact]
    public void MarkPaid_AnOpenOne_KeepsTheMoneysRecord()
    {
        var payment = AtTheBank();
        var paymentId = Guid.CreateVersion7();

        payment.MarkPaid(paymentId, "201", "502229******5995", Later);

        payment.Status.ShouldBe(OnlinePaymentStatus.Paid);
        payment.PaymentId.ShouldBe(paymentId);
        payment.ReferenceNumber.ShouldBe("201");
        payment.CardNumber.ShouldBe("502229******5995");
        payment.AcceptedAt.ShouldBe(Later);
        payment.SettledAt.ShouldBe(Later);
    }

    [Fact]
    public void MarkPaid_ASecondTime_ThrowsAndKeepsTheFirst()
    {
        var payment = AtTheBank();
        var first = Guid.CreateVersion7();
        payment.MarkPaid(first, "201", null, Later);

        Should.Throw<InvalidOperationException>(() => payment.MarkPaid(Guid.CreateVersion7(), "202", null, Later));

        payment.PaymentId.ShouldBe(first);
    }

    [Fact]
    public void MarkPaid_AfterFailedOrNotAccepted_StillRecordsTheMoney()
    {
        var failed = AtTheBank();
        failed.MarkFailed(Later);
        var notAccepted = AtTheBank();
        notAccepted.MarkNotAccepted(Later);

        failed.MarkPaid(Guid.CreateVersion7(), "201", null, Later);
        notAccepted.MarkPaid(Guid.CreateVersion7(), "202", null, Later);

        failed.Status.ShouldBe(OnlinePaymentStatus.Paid);
        notAccepted.Status.ShouldBe(OnlinePaymentStatus.Paid);
    }

    [Fact]
    public void MarkFailedOrNotAccepted_APaidOne_ChangesNothing()
    {
        var payment = AtTheBank();
        payment.MarkPaid(Guid.CreateVersion7(), "201", null, Later);

        payment.MarkFailed(Later.AddMinutes(1));
        payment.MarkNotAccepted(Later.AddMinutes(1));

        payment.Status.ShouldBe(OnlinePaymentStatus.Paid);
        payment.SettledAt.ShouldBe(Later);
    }

    [Fact]
    public void MarkFailed_ANotAcceptedOne_ChangesNothing()
    {
        // Its money goes back: «failed» would tell the member nothing had been paid.
        var payment = AtTheBank();
        payment.MarkNotAccepted(Later);

        payment.MarkFailed(Later.AddMinutes(1));

        payment.Status.ShouldBe(OnlinePaymentStatus.NotAccepted);
    }

    private static OnlinePayment Paid()
    {
        var payment = AtTheBank();
        payment.MarkPaid(Guid.CreateVersion7(), "201", "502229******5995", Later);

        return payment;
    }

    private static OnlinePayment AtTheBank()
    {
        var payment = OnlinePayment.StartPlan(MemberId, 12, 150_000m, StartedAt).Value;
        payment.SendToBank(Authority);

        return payment;
    }
}
