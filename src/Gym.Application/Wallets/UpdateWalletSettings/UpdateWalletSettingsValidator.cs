using FluentValidation;

using Gym.Application.Payments;

namespace Gym.Application.Wallets.UpdateWalletSettings;

/// <summary>
/// Each given limit is a valid amount of money, so the form hears which box is wrong. What the three
/// must be to each other, and to the prices, is <see cref="Domain.Payments.WalletSettings.Update"/>'s.
/// </summary>
public sealed class UpdateWalletSettingsValidator : AbstractValidator<UpdateWalletSettingsCommand>
{
    public UpdateWalletSettingsValidator()
    {
        RuleFor(command => command.MinCharge).ValidOptionalAmount();
        RuleFor(command => command.MaxCharge).ValidOptionalAmount();
        RuleFor(command => command.MaxBalance).ValidOptionalAmount();
    }
}
