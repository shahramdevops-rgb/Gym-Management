namespace Gym.Application.Cafe.CancelCafeOrder;

/// <param name="Reason">
/// Why the sale is being undone. Required: a cancelled order is kept, not erased, and the reason
/// is the whole record of what happened (BUSINESS_RULES.md §8).
/// </param>
/// <param name="NeverReceivedAmount">
/// Set when the Owner says that what the desk entered as taken for it never came (BUSINESS_RULES.md §18): all
/// that would be undone, as the form showed it (<see cref="Payments.PreviewCancel.CancelPreviewResponse.ToUndo"/>).
/// That money comes off the money received and does not go on the wallet. Refused from Staff, and when it is no
/// longer that much.
/// </param>
public sealed record CancelCafeOrderCommand(string Reason, decimal? NeverReceivedAmount = null);
