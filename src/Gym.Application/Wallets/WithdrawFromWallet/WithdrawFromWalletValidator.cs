using FluentValidation;

using Gym.Application.Payments;

namespace Gym.Application.Wallets.WithdrawFromWallet;

/// <summary>The same money checks as every payment form, and the reason every refund has.</summary>
public sealed class WithdrawFromWalletValidator : AbstractValidator<WithdrawFromWalletCommand>
{
    public WithdrawFromWalletValidator()
    {
        RuleFor(command => command.Amount).ValidAmount();
        RuleFor(command => command.Method).ValidMoneyMethod();
        RuleFor(command => command.ReferenceNumber).ValidReferenceNumber();
        RuleFor(command => command.Reason).ValidRefundReason();
        RuleFor(command => command.RequestId).ValidWalletRequestId();
    }
}
