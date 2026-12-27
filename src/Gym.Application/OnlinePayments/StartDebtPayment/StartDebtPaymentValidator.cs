using FluentValidation;

namespace Gym.Application.OnlinePayments.StartDebtPayment;

public sealed class StartDebtPaymentValidator : AbstractValidator<StartDebtPaymentCommand>
{
    public StartDebtPaymentValidator() => RuleFor(command => command.Items).ValidOwedItems();
}
