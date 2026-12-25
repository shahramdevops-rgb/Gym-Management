using FluentValidation;

using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.RecordRefundSent;

public sealed class RecordRefundSentValidator : AbstractValidator<RecordRefundSentCommand>
{
    public RecordRefundSentValidator()
    {
        RuleFor(command => command.TrackingNumber)
            .NotEmpty()
            .WithErrorCode(OnlinePaymentErrors.RefundTrackingNumberRequired.Code)
            .WithMessage(OnlinePaymentErrors.RefundTrackingNumberRequired.Description)
            .MaximumLength(Payment.ReferenceNumberMaxLength)
            .WithErrorCode(OnlinePaymentErrors.RefundTrackingNumberTooLong.Code)
            .WithMessage(OnlinePaymentErrors.RefundTrackingNumberTooLong.Description);
    }
}
