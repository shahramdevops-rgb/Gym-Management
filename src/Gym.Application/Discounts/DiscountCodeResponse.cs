using System.Text.Json.Serialization;

using Gym.Domain.Discounts;

namespace Gym.Application.Discounts;

/// <summary>One of the Owner's discount codes, with what became of it (BUSINESS_RULES.md §3 <i>Discount codes</i>).</summary>
/// <param name="Value">A whole percentage, or an amount in Toman, by <see cref="Kind"/>.</param>
/// <param name="LastDay">The last day it may be used on.</param>
/// <param name="MaxUses">The most plans it may be used for; <c>null</c> when nobody counts.</param>
/// <param name="MemberId">The one member it is for; <c>null</c> when it is anyone's.</param>
/// <param name="State">Calculated for the gym's today; never stored.</param>
/// <param name="Uses">The plans sold with it, cancelled ones not counted.</param>
/// <param name="TotalDiscount">What it has taken off those plans, in Toman.</param>
public sealed record DiscountCodeResponse(
    Guid Id,
    string Code,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DiscountKind>))] DiscountKind Kind,
    decimal Value,
    DateOnly LastDay,
    int? MaxUses,
    Guid? MemberId,
    string? MemberFullName,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DiscountCodeState>))] DiscountCodeState State,
    int Uses,
    decimal TotalDiscount,
    DateTimeOffset CreatedAt);

/// <summary>What the Owner's list says of a code: the first that applies wins, in this order.</summary>
public enum DiscountCodeState
{
    Stopped,
    Expired,
    UsedUp,
    Active,
}
