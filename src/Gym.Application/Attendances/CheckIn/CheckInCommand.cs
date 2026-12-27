using System.Text.Json.Serialization;

namespace Gym.Application.Attendances.CheckIn;

/// <param name="LockerId">
/// The place the desk chose for the visit (BUSINESS_RULES.md §7, step 3): the locker it clicked,
/// or <c>null</c> for a reserve place, which only works when every locker is full (§6).
/// </param>
/// <param name="Sale">
/// Something to sell the member first, when they have nothing usable today: a single visit or a
/// plan. The sale and the check-in are one transaction, so a subscription sold at the locker always
/// comes with that locker (§7 <i>Confirming at the front desk</i>, roadmap 6.5.7). <c>null</c> for
/// an ordinary check-in.
/// </param>
public sealed record CheckInCommand(Guid? LockerId, CheckInSale? Sale = null);

/// <param name="Kind">What is sold.</param>
/// <param name="SessionCount">
/// A plan's sessions (§3); the server works its days out from them. Only for
/// <see cref="CheckInSaleKind.Membership"/> and <see cref="CheckInSaleKind.FreeMembership"/>.
/// </param>
/// <param name="Reason">
/// Why a free plan is given (BUSINESS_RULES.md §4 <i>Free plan</i>). Only for
/// <see cref="CheckInSaleKind.FreeMembership"/>, where it is required.
/// </param>
/// <param name="DiscountCode">
/// As it was typed (§3 <i>Discount codes</i>). Only for <see cref="CheckInSaleKind.Membership"/>.
/// </param>
/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time. Otherwise the sale comes off it by itself, as far
/// as it goes (§18 <i>By itself</i>).
/// </param>
public sealed record CheckInSale(
    [property: JsonConverter(typeof(JsonStringEnumConverter<CheckInSaleKind>))] CheckInSaleKind Kind,
    int? SessionCount = null,
    string? Reason = null,
    string? DiscountCode = null,
    bool LeaveWallet = false);

public enum CheckInSaleKind
{
    /// <summary>One visit for today at the single-visit price (BUSINESS_RULES.md §4).</summary>
    SingleVisit,

    /// <summary>A plan of so many sessions at the session price, for the days they give (BUSINESS_RULES.md §3).</summary>
    Membership,

    /// <summary>
    /// A plan of so many sessions at price 0, with a reason, given by the Owner only
    /// (BUSINESS_RULES.md §4 <i>Free plan</i>, roadmap 6.5.39).
    /// </summary>
    FreeMembership,
}
