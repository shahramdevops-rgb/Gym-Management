using Gym.Domain.Payments;

namespace Gym.Domain.Tests.Payments;

/// <summary>
/// Money paid at the gateway that has to go back to the member's card (BUSINESS_RULES.md §17 <i>Cancelling
/// and giving the money back</i>, tasks 17.4 and 17.7).
/// </summary>
public sealed class OnlineRefundTests
{
    private static readonly Guid MemberId = Guid.CreateVersion7();
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly DateTimeOffset PaidAt = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = PaidAt.AddDays(1);

    [Fact]
    public void Owe_APlanBoughtOnline_IsNotSentYet()
    {
        var (purchase, payment) = PlanBought();
        var refund = RefundOf(payment);

        var owed = OnlineRefund.Owe(purchase, payment, refund);

        (owed.OnlinePaymentId, owed.PaymentId, owed.RefundPaymentId).ShouldBe((purchase.Id, payment.Id, refund.Id));
        (owed.TrackingNumber, owed.SentAt, owed.SentByUserId).ShouldBe((null, null, null));
    }

    [Fact]
    public void Owe_EachOfTwoDebtsPaidTogether_IsARefundOfItsOwn()
    {
        SettlementItem cafe = new(PaymentTargetKind.CafeOrder, Guid.CreateVersion7(), new DateOnly(2026, 12, 1), 140_000m);
        SettlementItem aerobic = new(PaymentTargetKind.ServiceCharge, Guid.CreateVersion7(), new DateOnly(2026, 12, 1), 50_000m);
        var purchase = OnlinePayment.StartDebt(MemberId, [cafe, aerobic], PaidAt).Value;
        purchase.SendToBank("A1");
        var payments = purchase.Items
            .Select(item => Payment.RegisterOnlineForDebt(item.Kind, item.ItemId, item.Amount, "201", PaidAt, purchase.Id).Value)
            .ToList();
        purchase.MarkPaid(payments[0].Id, "201", null, PaidAt);

        // The second one is not the row the purchase keeps: it is known by the settlement they share.
        var owed = payments.Select(payment => OnlineRefund.Owe(purchase, payment, RefundOf(payment))).ToList();

        owed.Select(refund => refund.PaymentId).ShouldBe(payments.Select(payment => payment.Id));
        owed.ShouldAllBe(refund => refund.OnlinePaymentId == purchase.Id);
    }

    [Fact]
    public void Owe_WhatDoesNotFit_Throws()
    {
        var (purchase, payment) = PlanBought();
        var (another, _) = PlanBought();
        var open = OnlinePayment.StartPlan(MemberId, 12, 150_000m, PaidAt).Value;
        var part = Payment.RegisterRefundForSubscription(
            payment.SubscriptionId!.Value, 1_000m, PaymentMethod.Online, null, "انصراف", UserId, Later, walletMemberId: null).Value;

        // Not this purchase's money, a purchase nobody paid, not a refund, and not all of it.
        Should.Throw<InvalidOperationException>(() => OnlineRefund.Owe(another, payment, RefundOf(payment)));
        Should.Throw<InvalidOperationException>(() => OnlineRefund.Owe(open, payment, RefundOf(payment)));
        Should.Throw<InvalidOperationException>(() => OnlineRefund.Owe(purchase, payment, payment));
        Should.Throw<InvalidOperationException>(() => OnlineRefund.Owe(purchase, payment, part));
    }

    [Fact]
    public void Owe_AWalletCharge_Throws()
    {
        // Nothing stands behind it to cancel: its money is given back from the wallet (§18).
        var charge = OnlinePayment.StartWalletCharge(MemberId, 500_000m, PaidAt).Value;
        charge.SendToBank("A1");
        var money = Payment.RegisterOnlineWalletCharge(MemberId, 500_000m, "201", PaidAt, charge.Id).Value;
        charge.MarkPaid(money.Id, "201", null, PaidAt);

        Should.Throw<InvalidOperationException>(() => OnlineRefund.Owe(charge, money, money));
    }

    [Fact]
    public void RecordSent_ByTheOwner_KeepsTheNumberWhenAndWho()
    {
        var owed = Owed();

        owed.RecordSent("  140510041234 ", UserId, Later).IsSuccess.ShouldBeTrue();

        (owed.TrackingNumber, owed.SentAt, owed.SentByUserId).ShouldBe(("140510041234", Later, UserId));
    }

    [Fact]
    public void RecordSent_ASecondTime_FailsAndKeepsTheFirst()
    {
        var owed = Owed();
        owed.RecordSent("123", UserId, Later);

        owed.RecordSent("456", UserId, Later).Error.ShouldBe(OnlinePaymentErrors.RefundAlreadySent);

        owed.TrackingNumber.ShouldBe("123");
    }

    [Fact]
    public void RecordSent_BlankOrTooLongNumber_FailsAndIsStillOwed()
    {
        var owed = Owed();

        owed.RecordSent("   ", UserId, Later).Error.ShouldBe(OnlinePaymentErrors.RefundTrackingNumberRequired);
        owed.RecordSent(new string('1', Payment.ReferenceNumberMaxLength + 1), UserId, Later).Error
            .ShouldBe(OnlinePaymentErrors.RefundTrackingNumberTooLong);

        owed.SentAt.ShouldBeNull();
    }

    private static OnlineRefund Owed()
    {
        var (purchase, payment) = PlanBought();

        return OnlineRefund.Owe(purchase, payment, RefundOf(payment));
    }

    private static (OnlinePayment Purchase, Payment Payment) PlanBought()
    {
        var purchase = OnlinePayment.StartPlan(MemberId, 12, 150_000m, PaidAt).Value;
        purchase.SendToBank("A1");
        var payment = Payment.RegisterOnlineForSubscription(Guid.CreateVersion7(), purchase.Amount, "201", PaidAt).Value;
        purchase.MarkPaid(payment.Id, "201", "502229******5995", PaidAt);

        return (purchase, payment);
    }

    private static Payment RefundOf(Payment paid) =>
        paid.SubscriptionId is { } planId
            ? Payment.RegisterRefundForSubscription(planId, paid.Amount, PaymentMethod.Online, null, "انصراف", UserId, Later, walletMemberId: null).Value
            : paid.CafeOrderId is { } orderId
                ? Payment.RegisterRefundForCafeOrder(orderId, paid.Amount, PaymentMethod.Online, null, "انصراف", UserId, Later, walletMemberId: null).Value
                : Payment.RegisterRefundForServiceCharge(paid.ServiceChargeId!.Value, paid.Amount, PaymentMethod.Online, null, "انصراف", UserId, Later, walletMemberId: null).Value;
}
