using FluentValidation;

namespace Gym.Application.Payments.UndoPayment;

public sealed class UndoPaymentValidator : AbstractValidator<UndoPaymentCommand>
{
    public UndoPaymentValidator()
    {
        RuleFor(command => command.Reason).ValidRefundReason();
    }
}
