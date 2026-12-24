using Gym.Application.Notifications.SendWalletChargeSms;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// What Hangfire calls to send the member's SMS about one charge of their wallet (BUSINESS_RULES.md
/// §18 <i>The SMS for a charge</i>, task 18.3). A thin wrapper, so the Hangfire attributes stay in this layer
/// and the sending in Application.
/// </summary>
public sealed class WalletChargeSmsJob(SendWalletChargeSmsHandler handler)
{
    /// <summary>Longer than the longest send: its retries wait 6 minutes in all.</summary>
    public const int LockTimeoutSeconds = 3600;

    /// <remarks>
    /// One at a time and a few automatic retries, for the reasons written on
    /// <see cref="SubscriptionReceiptJob"/>: a row found <c>Pending</c> was left by a job that
    /// stopped, and is marked <c>Unknown</c> rather than sent twice.
    /// </remarks>
    [DisableConcurrentExecution(LockTimeoutSeconds)]
    [AutomaticRetry(Attempts = 3)]
    public Task Send(Guid paymentId, CancellationToken cancellationToken) =>
        handler.Handle(paymentId, cancellationToken);
}
