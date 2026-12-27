using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

namespace Gym.Domain.Tests.Payments;

/// <summary>The rows that move a member's wallet (BUSINESS_RULES.md §18, ADR 0013).</summary>
public sealed class WalletPaymentTests
{
    private static readonly Guid MemberId = Guid.CreateVersion7();
    private static readonly Guid ItemId = Guid.CreateVersion7();
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly DateTimeOffset PaidAt = DateTimeOffset.UtcNow;

    // ---- A plan bought in the app ----

    [Fact]
    public void RegisterFromWalletInApp_APlan_IsPaidByTheWalletAndReceivedByNobody()
    {
        var paid = Payment.RegisterFromWalletInApp(ItemId, 1_800_000m, PaidAt, MemberId).Value;

        paid.SubscriptionId.ShouldBe(ItemId);
        paid.WalletMemberId.ShouldBe(MemberId);
        paid.Kind.ShouldBe(PaymentKind.Payment);
        paid.Method.ShouldBe(PaymentMethod.Wallet);
        paid.Amount.ShouldBe(1_800_000m);
        paid.ReceivedByUserId.ShouldBeNull();
        paid.WalletRequestId.ShouldBeNull();
        WalletRules.MovementOf(paid.Kind, paid.Method).ShouldBe(WalletMovementKind.Spent);
    }

    // ---- A debt paid in the app (17.7) ----

    [Theory]
    [InlineData(PaymentTargetKind.Subscription)]
    [InlineData(PaymentTargetKind.ServiceCharge)]
    [InlineData(PaymentTargetKind.CafeOrder)]
    public void RegisterForDebt_InTheApp_IsOneOfASettlementReceivedByNobody(PaymentTargetKind kind)
    {
        var settlementId = Guid.CreateVersion7();

        var fromWallet = Payment.RegisterFromWalletForDebt(kind, ItemId, 85_000m, PaidAt, MemberId, settlementId).Value;
        var online = Payment.RegisterOnlineForDebt(kind, ItemId, 85_000m, "1001", PaidAt, settlementId).Value;

        foreach (var paid in new[] { fromWallet, online })
        {
            (paid.SubscriptionId, paid.ServiceChargeId, paid.CafeOrderId).ShouldBe((
                kind == PaymentTargetKind.Subscription ? ItemId : null,
                kind == PaymentTargetKind.ServiceCharge ? ItemId : null,
                kind == PaymentTargetKind.CafeOrder ? ItemId : null));
            (paid.Kind, paid.Amount, paid.ReceivedByUserId, paid.SettlementId).ShouldBe((PaymentKind.Payment, 85_000m, null, settlementId));
        }

        (fromWallet.Method, fromWallet.WalletMemberId, fromWallet.ReferenceNumber).ShouldBe((PaymentMethod.Wallet, MemberId, null));
        (online.Method, online.WalletMemberId, online.ReferenceNumber).ShouldBe((PaymentMethod.Online, null, "1001"));
    }

    // ---- Charging online ----

    [Fact]
    public void RegisterOnlineWalletCharge_VerifiedMoney_IsAChargeNobodyAtTheDeskTook()
    {
        var onlinePaymentId = Guid.CreateVersion7();

        var paid = Payment.RegisterOnlineWalletCharge(MemberId, 500_000m, "1001", PaidAt, onlinePaymentId).Value;

        paid.WalletMemberId.ShouldBe(MemberId);
        paid.SubscriptionId.ShouldBeNull();
        paid.Method.ShouldBe(PaymentMethod.Online);
        paid.ReferenceNumber.ShouldBe("1001");
        paid.ReceivedByUserId.ShouldBeNull();
        // The unique index on it keeps the same money from being written twice.
        paid.WalletRequestId.ShouldBe(onlinePaymentId);
        WalletRules.MovementOf(paid.Kind, paid.Method).ShouldBe(WalletMovementKind.Charge);
    }

    // ---- A charge pays what was owed (18.8) ----

    [Theory]
    [InlineData(PaymentTargetKind.Subscription)]
    [InlineData(PaymentTargetKind.ServiceCharge)]
    [InlineData(PaymentTargetKind.CafeOrder)]
    public void PayDebt_AnOpenItem_IsPaidFromTheWalletJustAfterTheCharge(PaymentTargetKind kind)
    {
        var charge = Payment.RegisterWalletCharge(MemberId, 1_000_000m, PaymentMethod.Card, "123", UserId, PaidAt, Guid.CreateVersion7()).Value;

        var paid = charge.PayDebt(kind, ItemId, 85_000m);

        (paid.SubscriptionId, paid.ServiceChargeId, paid.CafeOrderId).ShouldBe((
            kind == PaymentTargetKind.Subscription ? ItemId : null,
            kind == PaymentTargetKind.ServiceCharge ? ItemId : null,
            kind == PaymentTargetKind.CafeOrder ? ItemId : null));
        (paid.Kind, paid.Method, paid.Amount, paid.WalletMemberId).ShouldBe((PaymentKind.Payment, PaymentMethod.Wallet, 85_000m, MemberId));
        paid.ReceivedByUserId.ShouldBe(UserId);
        // One handover of money: the rows a charge paid stand together under it, and after it.
        paid.SettlementId.ShouldBe(charge.Id);
        paid.PaidAt.ShouldBeGreaterThan(charge.PaidAt);
        paid.WalletRequestId.ShouldBeNull();
        WalletRules.MovementOf(paid.Kind, paid.Method).ShouldBe(WalletMovementKind.Spent);
    }

    [Fact]
    public void PayDebt_OfAChargeAtTheGateway_IsReceivedByNobody()
    {
        var charge = Payment.RegisterOnlineWalletCharge(MemberId, 500_000m, "1001", PaidAt, Guid.CreateVersion7()).Value;

        charge.PayDebt(PaymentTargetKind.CafeOrder, ItemId, 85_000m).ReceivedByUserId.ShouldBeNull();
    }

    [Fact]
    public void PayDebt_OfAPaymentThatIsNoCharge_Throws()
    {
        var spent = Payment.RegisterFromWalletInApp(ItemId, 1_800_000m, PaidAt, MemberId).Value;

        Should.Throw<InvalidOperationException>(() => spent.PayDebt(PaymentTargetKind.CafeOrder, ItemId, 85_000m));
    }

    // ---- Charging ----

    [Fact]
    public void RegisterWalletCharge_PositiveAmount_IsAPaymentOnNoItem()
    {
        var charge = Payment.RegisterWalletCharge(MemberId, 1_000_000m, PaymentMethod.Card, "123", UserId, PaidAt, Guid.CreateVersion7()).Value;

        charge.WalletMemberId.ShouldBe(MemberId);
        charge.SubscriptionId.ShouldBeNull();
        charge.ServiceChargeId.ShouldBeNull();
        charge.CafeOrderId.ShouldBeNull();
        charge.Kind.ShouldBe(PaymentKind.Payment);
        charge.Amount.ShouldBe(1_000_000m);
        charge.Method.ShouldBe(PaymentMethod.Card);
        charge.ReceivedByUserId.ShouldBe(UserId);
        charge.Reason.ShouldBeNull();
    }

    [Fact]
    public void RegisterWalletMovement_KeepsTheDesksRequestId()
    {
        var requestId = Guid.CreateVersion7();

        Payment.RegisterWalletCharge(MemberId, 1_000m, PaymentMethod.Cash, null, UserId, PaidAt, requestId).Value
            .WalletRequestId.ShouldBe(requestId);
        Payment.RegisterWalletWithdrawal(MemberId, 1_000m, PaymentMethod.Cash, null, "دلیل", UserId, PaidAt, requestId).Value
            .WalletRequestId.ShouldBe(requestId);
        Should.Throw<ArgumentException>(() => Payment.RegisterWalletCharge(
            MemberId, 1_000m, PaymentMethod.Cash, null, UserId, PaidAt, Guid.Empty));
    }

    [Fact]
    public void RegisterWalletCharge_FromTheWalletItself_FailsWithMethodInvalid()
    {
        Payment.RegisterWalletCharge(MemberId, 1_000m, PaymentMethod.Wallet, null, UserId, PaidAt, Guid.CreateVersion7())
            .Error.ShouldBe(PaymentErrors.MethodInvalid);
    }

    [Fact]
    public void RegisterWalletMovement_OnlineByAStaffUser_FailsWithMethodInvalid()
    {
        // §17: only the gateway writes «درگاه», and it gives nothing back by itself.
        Payment.RegisterWalletCharge(MemberId, 1_000m, PaymentMethod.Online, null, UserId, PaidAt, Guid.CreateVersion7())
            .Error.ShouldBe(PaymentErrors.MethodInvalid);
        Payment.RegisterWalletWithdrawal(MemberId, 1_000m, PaymentMethod.Online, null, "دلیل", UserId, PaidAt, Guid.CreateVersion7())
            .Error.ShouldBe(PaymentErrors.MethodInvalid);
    }

    [Fact]
    public void RegisterWalletCharge_ZeroAmount_FailsWithAmountNotPositive()
    {
        Payment.RegisterWalletCharge(MemberId, 0m, PaymentMethod.Cash, null, UserId, PaidAt, Guid.CreateVersion7())
            .Error.ShouldBe(PaymentErrors.AmountNotPositive);
    }

    [Fact]
    public void JoinSettlement_AWalletCharge_Throws()
    {
        var charge = Payment.RegisterWalletCharge(MemberId, 1_000m, PaymentMethod.Cash, null, UserId, PaidAt, Guid.CreateVersion7()).Value;

        Should.Throw<InvalidOperationException>(() => charge.JoinSettlement(Guid.CreateVersion7()));
        charge.SettlementId.ShouldBeNull();
    }

    // ---- Giving back ----

    [Fact]
    public void RegisterWalletWithdrawal_WithReason_IsARefundOnNoItem()
    {
        var withdrawal = Payment.RegisterWalletWithdrawal(
            MemberId, 200_000m, PaymentMethod.BankTransfer, "77", "درخواست عضو", UserId, PaidAt, Guid.CreateVersion7()).Value;

        withdrawal.WalletMemberId.ShouldBe(MemberId);
        withdrawal.SubscriptionId.ShouldBeNull();
        withdrawal.Kind.ShouldBe(PaymentKind.Refund);
        withdrawal.Reason.ShouldBe("درخواست عضو");
    }

    [Fact]
    public void RegisterWalletWithdrawal_BlankReason_FailsWithRefundReasonRequired()
    {
        Payment.RegisterWalletWithdrawal(MemberId, 1_000m, PaymentMethod.Cash, null, "  ", UserId, PaidAt, Guid.CreateVersion7())
            .Error.ShouldBe(PaymentErrors.RefundReasonRequired);
    }

    [Fact]
    public void RegisterWalletWithdrawal_ToTheWalletItself_FailsWithMethodInvalid()
    {
        Payment.RegisterWalletWithdrawal(MemberId, 1_000m, PaymentMethod.Wallet, null, "دلیل", UserId, PaidAt, Guid.CreateVersion7())
            .Error.ShouldBe(PaymentErrors.MethodInvalid);
    }

    // ---- Paying an item from it ----

    [Fact]
    public void RegisterForItem_FromTheWallet_IsOnTheItemAndNamesTheWallet()
    {
        var plan = Payment.RegisterForSubscription(ItemId, 100m, PaymentMethod.Wallet, null, UserId, PaidAt, MemberId).Value;
        var charge = Payment.RegisterForServiceCharge(ItemId, 100m, PaymentMethod.Wallet, null, UserId, PaidAt, MemberId).Value;
        var order = Payment.RegisterForCafeOrder(ItemId, 100m, PaymentMethod.Wallet, null, UserId, PaidAt, MemberId).Value;

        plan.SubscriptionId.ShouldBe(ItemId);
        charge.ServiceChargeId.ShouldBe(ItemId);
        order.CafeOrderId.ShouldBe(ItemId);
        new[] { plan, charge, order }.ShouldAllBe(payment => payment.WalletMemberId == MemberId);
    }

    [Fact]
    public void ReturnToWallet_WhatWasPaidFromIt_NamesTheWalletAndNoOtherWay()
    {
        var refund = Payment.ReturnToWallet(
            PaymentTargetKind.Subscription, ItemId, 100m, PaymentMethod.Wallet, "انصراف", UserId, PaidAt, MemberId).Value;

        refund.WalletMemberId.ShouldBe(MemberId);
        refund.Kind.ShouldBe(PaymentKind.Refund);
        refund.ArrivedBy.ShouldBeNull();
    }

    // ---- What is cancelled goes to the wallet first ----

    [Theory]
    [InlineData(PaymentMethod.Cash)]
    [InlineData(PaymentMethod.Card)]
    [InlineData(PaymentMethod.BankTransfer)]
    [InlineData(PaymentMethod.Online)]
    public void ReturnToWallet_WhatWasPaidAnotherWay_RemembersHowItCame(PaymentMethod paidBy)
    {
        var returned = Payment.ReturnToWallet(
            PaymentTargetKind.CafeOrder, ItemId, 140_000m, paidBy, " انصراف ", UserId, PaidAt, MemberId).Value;

        (returned.CafeOrderId, returned.WalletMemberId, returned.Amount).ShouldBe((ItemId, MemberId, 140_000m));
        (returned.Kind, returned.Method, returned.ArrivedBy).ShouldBe((PaymentKind.Refund, PaymentMethod.Wallet, paidBy));
        (returned.Reason, returned.ReceivedByUserId).ShouldBe(("انصراف", UserId));
        // It adds to the balance, as any money a cancel returns to a wallet.
        WalletRules.Adds(WalletRules.MovementOf(returned.Kind, returned.Method)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(PaymentMethod.Online)]
    [InlineData(PaymentMethod.Wallet)]
    public void GiveBack_ByAWayTheDeskHasNot_FailsWithMethodInvalid(PaymentMethod method)
    {
        Payment.GiveBack(PaymentTargetKind.ServiceCharge, ItemId, 100m, method, "انصراف", UserId, PaidAt)
            .Error.ShouldBe(PaymentErrors.MethodInvalid);
    }

    // ---- «این پول دریافت نشده بود» ----

    [Theory]
    [InlineData(PaymentMethod.Cash)]
    [InlineData(PaymentMethod.Card)]
    [InlineData(PaymentMethod.BankTransfer)]
    public void Undo_MoneyTakenAtTheDesk_IsARefundOfAllOfItByItsOwnMethod(PaymentMethod method)
    {
        var payment = Payment.RegisterForServiceCharge(ItemId, 50_000m, method, "12", UserId, PaidAt, walletMemberId: null).Value;
        var owner = Guid.CreateVersion7();
        var later = PaidAt.AddDays(2);

        var undone = payment.Undo("نیامده بود", owner, later).Value;

        payment.WasTakenAtTheDesk.ShouldBeTrue();
        (undone.ServiceChargeId, undone.UndoesPaymentId).ShouldBe((ItemId, payment.Id));
        (undone.Kind, undone.Method, undone.Amount).ShouldBe((PaymentKind.Refund, method, 50_000m));
        (undone.Reason, undone.ReceivedByUserId, undone.PaidAt).ShouldBe(("نیامده بود", owner, later));
        (undone.WalletMemberId, undone.ArrivedBy, undone.SettlementId, undone.ReferenceNumber).ShouldBe((null, null, null, null));
    }

    [Fact]
    public void Undo_OneOfASettlement_IsNoPartOfTheSettlementItself()
    {
        var payment = Payment.RegisterForCafeOrder(ItemId, 50_000m, PaymentMethod.Cash, null, UserId, PaidAt, walletMemberId: null).Value;
        payment.JoinSettlement(Guid.CreateVersion7());

        payment.Undo("نیامده بود", UserId, PaidAt).Value.SettlementId.ShouldBeNull();
    }

    [Fact]
    public void Undo_WithoutAReason_FailsWithRefundReasonRequired()
    {
        Payment.RegisterForSubscription(ItemId, 100m, PaymentMethod.Cash, null, UserId, PaidAt, walletMemberId: null).Value
            .Undo("  ", UserId, PaidAt).Error.ShouldBe(PaymentErrors.RefundReasonRequired);
    }

    [Fact]
    public void Undo_WhatTheDeskDidNotTake_FailsWithCannotBeUndone()
    {
        // The bank has confirmed the first, the second came off a real balance, a charge is given back from
        // the wallet, and a refund took nothing.
        Payment[] rows =
        [
            Payment.RegisterOnlineForSubscription(ItemId, 100m, "201", PaidAt).Value,
            Payment.RegisterForSubscription(ItemId, 100m, PaymentMethod.Wallet, null, UserId, PaidAt, MemberId).Value,
            Payment.RegisterWalletCharge(MemberId, 1_000m, PaymentMethod.Cash, null, UserId, PaidAt, Guid.CreateVersion7()).Value,
            Payment.GiveBack(PaymentTargetKind.Subscription, ItemId, 100m, PaymentMethod.Cash, "انصراف", UserId, PaidAt).Value,
        ];

        rows.ShouldAllBe(row => !row.WasTakenAtTheDesk && row.Undo("دلیل", UserId, PaidAt).Error == PaymentErrors.CannotBeUndone);
    }

    [Fact]
    public void RegisterForItem_WalletMethodWithoutItsMember_Throws()
    {
        // A handler that forgets whose wallet it is would take the money from nobody.
        Should.Throw<ArgumentException>(() =>
            Payment.RegisterForSubscription(ItemId, 100m, PaymentMethod.Wallet, null, UserId, PaidAt, walletMemberId: null));
    }

    [Fact]
    public void RegisterForItem_AnotherMethodWithAWallet_Throws()
    {
        // Cash that also came off the wallet would be taken from the member twice.
        Should.Throw<ArgumentException>(() =>
            Payment.RegisterForCafeOrder(ItemId, 100m, PaymentMethod.Cash, null, UserId, PaidAt, MemberId));
    }

    // ---- What it may pay for ----

    [Theory]
    [InlineData(PaymentTargetKind.Subscription, null, true)]
    [InlineData(PaymentTargetKind.CafeOrder, null, true)]
    [InlineData(PaymentTargetKind.ServiceCharge, ServiceChargeKind.Cardio, true)]
    [InlineData(PaymentTargetKind.ServiceCharge, ServiceChargeKind.Miscellaneous, false)]
    [InlineData(PaymentTargetKind.ServiceCharge, ServiceChargeKind.Analysis, false)]
    [InlineData(PaymentTargetKind.ServiceCharge, ServiceChargeKind.Other, false)]
    [InlineData(PaymentTargetKind.Wallet, null, false)]
    public void CanPayFor_EachKind_IsOnlyTheGymsOwnThings(PaymentTargetKind target, ServiceChargeKind? kind, bool expected)
    {
        WalletRules.CanPayFor(target, kind).ShouldBe(expected);
    }

    // ---- What each row is ----

    [Theory]
    [InlineData(PaymentKind.Payment, PaymentMethod.Cash, WalletMovementKind.Charge, true)]
    [InlineData(PaymentKind.Payment, PaymentMethod.Card, WalletMovementKind.Charge, true)]
    [InlineData(PaymentKind.Refund, PaymentMethod.BankTransfer, WalletMovementKind.Withdrawal, false)]
    [InlineData(PaymentKind.Payment, PaymentMethod.Wallet, WalletMovementKind.Spent, false)]
    [InlineData(PaymentKind.Refund, PaymentMethod.Wallet, WalletMovementKind.Returned, true)]
    public void MovementOf_EachKindOfRow_IsNamedAndSaysWhetherItAdds(
        PaymentKind kind, PaymentMethod method, WalletMovementKind expected, bool adds)
    {
        WalletRules.MovementOf(kind, method).ShouldBe(expected);
        WalletRules.Adds(expected).ShouldBe(adds);
    }
}
