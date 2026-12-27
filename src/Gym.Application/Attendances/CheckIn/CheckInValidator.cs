using FluentValidation;

using Gym.Domain.Attendances;
using Gym.Domain.Subscriptions;

namespace Gym.Application.Attendances.CheckIn;

/// <summary>
/// The shape of the optional sale. A plan's sessions follow the same limits as selling one from the
/// profile, under the same error codes, and are reported as <c>sessionCount</c> so the sale form in
/// the check-in box shows them under their field. A free plan's reason is reported as
/// <c>reason</c>, as on the profile's free plan form.
/// </summary>
public sealed class CheckInValidator : AbstractValidator<CheckInCommand>
{
    public CheckInValidator()
    {
        When(command => command.Sale is not null, () =>
        {
            RuleFor(command => command.Sale!.Kind)
                .IsInEnum()
                .WithErrorCode(AttendanceErrors.SaleInvalid.Code)
                .WithMessage(AttendanceErrors.SaleInvalid.Description);

            When(command => command.Sale!.Kind is CheckInSaleKind.Membership or CheckInSaleKind.FreeMembership, () =>
            {
                // A missing count carries the same code as too few: the form has one message per
                // field, not one per kind of mistake.
                RuleFor(command => command.Sale!.SessionCount)
                    .Must(sessions => sessions >= Subscription.MinSessionCount)
                    .OverridePropertyName("sessionCount")
                    .WithErrorCode(SubscriptionErrors.SessionCountTooLow.Code)
                    .WithMessage(SubscriptionErrors.SessionCountTooLow.Description);

                RuleFor(command => command.Sale!.SessionCount)
                    .Must(sessions => sessions is null || sessions <= Subscription.MaxSessionCount)
                    .OverridePropertyName("sessionCount")
                    .WithErrorCode(SubscriptionErrors.SessionCountTooHigh.Code)
                    .WithMessage(SubscriptionErrors.SessionCountTooHigh.Description);
            });

            // The same limits as the profile's free plan (SellFreeSubscriptionValidator), checked
            // before anything touches the database. Whitespace alone is no reason, as in the entity.
            When(command => command.Sale!.Kind == CheckInSaleKind.FreeMembership, () =>
            {
                RuleFor(command => command.Sale!.Reason)
                    .Must(reason => !string.IsNullOrWhiteSpace(reason))
                    .OverridePropertyName("reason")
                    .WithErrorCode(SubscriptionErrors.FreeReasonRequired.Code)
                    .WithMessage(SubscriptionErrors.FreeReasonRequired.Description);

                RuleFor(command => command.Sale!.Reason)
                    .Must(reason => reason is null || reason.Length <= Subscription.FreeReasonMaxLength)
                    .OverridePropertyName("reason")
                    .WithErrorCode(SubscriptionErrors.FreeReasonTooLong.Code)
                    .WithMessage(SubscriptionErrors.FreeReasonTooLong.Description);
            });

            // A single visit is always one day and one session (§4); a session count sent with it
            // means the caller thinks it is selling something else.
            When(command => command.Sale!.Kind == CheckInSaleKind.SingleVisit, () =>
            {
                RuleFor(command => command.Sale)
                    .Must(sale => sale!.SessionCount is null)
                    .WithErrorCode(AttendanceErrors.SaleInvalid.Code)
                    .WithMessage(AttendanceErrors.SaleInvalid.Description);
            });

            // Only a plan that is sold has a price a code can take something off.
            When(command => command.Sale!.Kind != CheckInSaleKind.Membership, () =>
            {
                RuleFor(command => command.Sale)
                    .Must(sale => string.IsNullOrWhiteSpace(sale!.DiscountCode))
                    .WithErrorCode(AttendanceErrors.SaleInvalid.Code)
                    .WithMessage(AttendanceErrors.SaleInvalid.Description);
            });

            // A reason belongs to a free plan only: one sent with a paid sale means the caller
            // thinks it is giving something away.
            When(command => command.Sale!.Kind != CheckInSaleKind.FreeMembership, () =>
            {
                RuleFor(command => command.Sale)
                    .Must(sale => sale!.Reason is null)
                    .WithErrorCode(AttendanceErrors.SaleInvalid.Code)
                    .WithMessage(AttendanceErrors.SaleInvalid.Description);
            });
        });
    }
}
