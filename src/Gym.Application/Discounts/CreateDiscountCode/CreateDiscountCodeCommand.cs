using System.Text.Json.Serialization;

using Gym.Domain.Discounts;

namespace Gym.Application.Discounts.CreateDiscountCode;

/// <param name="Code">3 to 20 Latin letters and digits, in any case (BUSINESS_RULES.md §3 <i>Discount codes</i>).</param>
/// <param name="Value">A whole percentage from 1 to 99, or an amount in Toman.</param>
/// <param name="LastDay">The last day it may be used on.</param>
/// <param name="MaxUses">The most plans it may be used for; <c>null</c> for no limit.</param>
/// <param name="MemberId">The one member it is for; <c>null</c> for anyone.</param>
public sealed record CreateDiscountCodeCommand(
    string Code,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DiscountKind>))] DiscountKind Kind,
    decimal Value,
    DateOnly LastDay,
    int? MaxUses = null,
    Guid? MemberId = null);
