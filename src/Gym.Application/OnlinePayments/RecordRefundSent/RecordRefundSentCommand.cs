namespace Gym.Application.OnlinePayments.RecordRefundSent;

/// <param name="TrackingNumber">The bank's tracking number of the transfer to the member's card.</param>
public sealed record RecordRefundSentCommand(string TrackingNumber);
