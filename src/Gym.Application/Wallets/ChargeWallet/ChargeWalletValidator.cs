using FluentValidation;

using Gym.Application.Payments;

namespace Gym.Application.Wallets.ChargeWallet;

/// <summary>The same money checks as every payment form; a wallet is never charged from a wallet.</summary>
public sealed class ChargeWalletValidator : AbstractValidator<ChargeWalletCommand>
{
    public ChargeWalletValidator()
    {
        RuleFor(command => command.Amount).ValidAmount();
        RuleFor(command => command.Method).ValidMoneyMethod();
        RuleFor(command => command.ReferenceNumber).ValidReferenceNumber();
        RuleFor(command => command.RequestId).ValidWalletRequestId();
    }
}
