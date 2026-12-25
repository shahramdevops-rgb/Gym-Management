namespace Gym.Application.Payments;

/// <summary>
/// Where the money of a refund «از درگاه» stands (BUSINESS_RULES.md §17 <i>Cancelling and giving the
/// money back</i>): the refund is written as the plan is cancelled, and the transfer to the member's
/// card is recorded after it is made.
/// </summary>
/// <param name="TrackingNumber">The transfer's tracking number; <c>null</c> until it is made.</param>
/// <param name="SentAt">When the transfer was recorded; <c>null</c> until then.</param>
public sealed record OnlineRefundSummary(string? TrackingNumber, DateTimeOffset? SentAt);
