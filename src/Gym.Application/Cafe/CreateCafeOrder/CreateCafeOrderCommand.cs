using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Cafe.CreateCafeOrder;

/// <param name="MemberId">
/// <c>null</c> for a walk-in customer. Naming a member is exactly the act of putting the purchase
/// on their account so the money can be collected later (BUSINESS_RULES.md §8).
/// </param>
/// <param name="Items">What was bought, one line per product.</param>
/// <param name="Payment">
/// Money handed over at the till, or <c>null</c> for an order left entirely on a member's account.
/// It may be less than the total: whatever is left stays on the account (§5, instalments). A
/// walk-in order must carry a payment for the whole total, because there is no account to leave a
/// balance on.
/// </param>
/// <param name="AttendanceId">
/// The open visit this was bought during, when it is rung up from the member's locker; it must be
/// <paramref name="MemberId"/>'s own visit, and still open, like a هوازی charge. <c>null</c> from
/// the till, where the handler ties the order to the member's open visit itself when they are
/// inside (BUSINESS_RULES.md §8). A guest's open visit, from their locker or picked at the till,
/// comes with no <paramref name="MemberId"/>: the order goes under the guest's name and may be
/// left unpaid until they check out (§7 <i>Guest visit</i>).
/// </param>
/// <param name="RequestId">
/// A new one for each order, and the same one when it is sent again after a lost answer, so it is
/// written once (BUSINESS_RULES.md §8). Not required: a till opened before a release goes on selling
/// with the page it has.
/// </param>
/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time. Otherwise what <paramref name="Payment"/> leaves
/// of a member's order comes off it by itself, as far as it goes (§18 <i>By itself</i>).
/// </param>
public sealed record CreateCafeOrderCommand(
    Guid? MemberId,
    IReadOnlyList<CafeOrderLine> Items,
    CafeOrderPayment? Payment,
    Guid? AttendanceId = null,
    Guid? RequestId = null,
    bool LeaveWallet = false);

public sealed record CafeOrderLine(Guid ProductId, int Quantity);

public sealed record CafeOrderPayment(
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber);
