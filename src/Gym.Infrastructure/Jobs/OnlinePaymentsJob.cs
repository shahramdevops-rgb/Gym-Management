using Gym.Application.OnlinePayments.SettleOnlinePayments;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// What Hangfire calls to settle the online payments nobody came back from (BUSINESS_RULES.md §17,
/// task 17.2). A thin wrapper, as <see cref="CancelledSmsResendJob"/> is.
/// </summary>
/// <remarks>
/// <b>No automatic retry</b>: the next run comes in minutes and finds whatever still waits.
/// <b>No lock against a second run</b>, unlike that job: two at once are harmless (the settler
/// records each payment once), a run ends itself long before the next one, and a lock left behind by
/// a crash would hold up money for the ten minutes Hangfire takes to notice.
/// </remarks>
public sealed class OnlinePaymentsJob(SettleOnlinePaymentsHandler handler)
{
    [AutomaticRetry(Attempts = 0)]
    public Task RunNew(CancellationToken cancellationToken) =>
        handler.Handle(older: false, cancellationToken);

    [AutomaticRetry(Attempts = 0)]
    public Task RunOlder(CancellationToken cancellationToken) =>
        handler.Handle(older: true, cancellationToken);
}
