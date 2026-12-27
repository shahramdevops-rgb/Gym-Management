using FluentValidation;

using Gym.Application.Payments;

namespace Gym.Application.OnlinePayments.StartWalletCharge;

/// <summary>A valid amount of money, as in every payment form; the limits are the handler's.</summary>
public sealed class StartWalletChargeValidator : AbstractValidator<StartWalletChargeCommand>
{
    public StartWalletChargeValidator() => RuleFor(command => command.Amount).ValidAmount();
}
