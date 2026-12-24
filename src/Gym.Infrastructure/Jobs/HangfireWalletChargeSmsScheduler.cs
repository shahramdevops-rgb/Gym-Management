using Gym.Application.Common.Sms;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// Each charge's SMS as a Hangfire background job (BUSINESS_RULES.md §18 <i>The SMS for a charge</i>, task
/// 18.3): enqueued for now, or scheduled for 10:00. Hangfire keeps both in its own tables, so a
/// message waiting for the morning outlives a restart.
/// </summary>
public sealed class HangfireWalletChargeSmsScheduler(IBackgroundJobClient jobs) : IWalletChargeSmsScheduler
{
    public void SendNow(Guid paymentId) =>
        jobs.Enqueue<WalletChargeSmsJob>(job => job.Send(paymentId, CancellationToken.None));

    public void SendAt(Guid paymentId, DateTimeOffset at) =>
        jobs.Schedule<WalletChargeSmsJob>(job => job.Send(paymentId, CancellationToken.None), at);
}
