using FluentValidation.Results;

using Gym.Application.Attendances.SettleGuestVisit;
using Gym.Application.Cafe.CreateCafeOrder;
using Gym.Application.Payments.RegisterPayment;
using Gym.Application.Payments.SettleMemberDebt;
using Gym.Application.Wallets.ChargeWallet;
using Gym.Application.Wallets.WithdrawFromWallet;
using Gym.Domain.Payments;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// Which methods every request that moves money at the desk accepts (BUSINESS_RULES.md §18, roadmap
/// 18.3): the wallet pays a member's items, and never stands for money that itself arrives or leaves.
/// No database: the validators are pure.
/// </summary>
public sealed class DeskPaymentMethodTests
{
    [Theory]
    [InlineData(PaymentMethod.Card, true, true)]
    [InlineData(PaymentMethod.BankTransfer, true, true)]
    [InlineData(PaymentMethod.Cash, true, true)]
    [InlineData(PaymentMethod.Wallet, true, false)]
    [InlineData(PaymentMethod.Online, false, false)]
    [InlineData((PaymentMethod)99, false, false)]
    public void Validate_EveryRequestThatMovesMoney_AcceptsOnlyItsMethods(
        PaymentMethod method, bool forAMembersItem, bool asMoney)
    {
        Check("a payment on an item", forAMembersItem,
            new RegisterPaymentValidator().Validate(new RegisterPaymentCommand(100_000m, method, null)));
        Check("a member's settlement", forAMembersItem, new SettleMemberDebtValidator().Validate(new SettleMemberDebtCommand(
            100_000m, method, null, [new SettleMemberDebtItem(PaymentTargetKind.Subscription, Guid.CreateVersion7(), 100_000m)])));
        Check("the cafe's till", forAMembersItem, new CreateCafeOrderValidator().Validate(new CreateCafeOrderCommand(
            null, [new CafeOrderLine(Guid.CreateVersion7(), 1)], new CafeOrderPayment(100_000m, method, null))));

        Check("a guest's settlement", asMoney,
            new SettleGuestVisitValidator().Validate(new SettleGuestVisitCommand(100_000m, method, null)));
        Check("a wallet's charge", asMoney,
            new ChargeWalletValidator().Validate(new ChargeWalletCommand(100_000m, method, null, Guid.CreateVersion7())));
        Check("a wallet's withdrawal", asMoney,
            new WithdrawFromWalletValidator().Validate(new WithdrawFromWalletCommand(100_000m, method, null, "درخواست عضو", Guid.CreateVersion7())));
    }

    // Everything but the method is right, so the method is the only thing that can be refused.
    private static void Check(string request, bool accepted, ValidationResult result) =>
        result.Errors.Select(error => error.ErrorCode)
            .ShouldBe(accepted ? [] : [PaymentErrors.MethodInvalid.Code], request);
}
