using System.Text.Json.Serialization;

using FluentValidation;

using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments;

/// <summary>One debt a member ticked to pay in the app (BUSINESS_RULES.md §17 <i>Paying a debt</i>).</summary>
/// <param name="Id">The subscription's, service charge's or cafe order's id, from «بدهی من».</param>
/// <param name="Outstanding">
/// What they read as owed on it, all of which is paid. Nothing is paid when that is no longer so.
/// </param>
public sealed record OwedItem(
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentTargetKind>))] PaymentTargetKind Kind,
    Guid Id,
    decimal Outstanding);

/// <summary>The checks both ways of paying a debt in the app share, with §5's own error codes.</summary>
public static class OwedItemRules
{
    public static IRuleBuilderOptions<T, IReadOnlyList<OwedItem>> ValidOwedItems<T>(
        this IRuleBuilderInitial<T, IReadOnlyList<OwedItem>> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithErrorCode(SettlementErrors.NoItems.Code).WithMessage(SettlementErrors.NoItems.Description)
            // «[null]» is a list with nothing in it to pay; the next check would fail on it.
            .Must(items => items.All(item => item is not null))
            .WithErrorCode(SettlementErrors.NoItems.Code).WithMessage(SettlementErrors.NoItems.Description)
            .Must(items => items.Select(item => item.Id).Distinct().Count() == items.Count)
            .WithErrorCode(SettlementErrors.DuplicateItem.Code).WithMessage(SettlementErrors.DuplicateItem.Description);
}
