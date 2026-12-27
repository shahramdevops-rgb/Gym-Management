namespace Gym.Application.Cafe.CancelCafeOrder;

/// <param name="Reason">
/// Why the sale is being undone. Required: a cancelled order is kept, not erased, and the reason
/// is the whole record of what happened (BUSINESS_RULES.md §8).
/// </param>
/// <param name="NeverReceived">
/// The Owner says that what the desk entered as taken for it never came (BUSINESS_RULES.md §18): that money
/// comes off the money received and does not go on the wallet. Refused from Staff.
/// </param>
public sealed record CancelCafeOrderCommand(string Reason, bool NeverReceived = false);
