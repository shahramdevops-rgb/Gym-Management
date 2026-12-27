using FluentValidation;

namespace Gym.Application.OnlinePayments.PayDebtFromWallet;

public sealed class PayDebtFromWalletValidator : AbstractValidator<PayDebtFromWalletCommand>
{
    public PayDebtFromWalletValidator() => RuleFor(command => command.Items).ValidOwedItems();
}
