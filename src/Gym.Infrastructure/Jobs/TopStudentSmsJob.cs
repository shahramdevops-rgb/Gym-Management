using Gym.Application.Notifications.SendTopStudentSms;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// What Hangfire calls to send one SMS of a month's first student (BUSINESS_RULES.md §15, task
/// 15.7t). A thin wrapper, as <see cref="ScheduleRequestSmsJob"/> is.
/// </summary>
public sealed class TopStudentSmsJob(SendTopStudentSmsHandler handler)
{
    /// <summary>Longer than the longest send: its retries wait 6 minutes in all.</summary>
    public const int LockTimeoutSeconds = 3600;

    /// <remarks>
    /// <b>One at a time</b>, which lets the handler treat a row it finds <c>Pending</c> as left over
    /// from a job that stopped; and a few automatic retries, safe for the same reason as the welcome's.
    /// </remarks>
    [DisableConcurrentExecution(LockTimeoutSeconds)]
    [AutomaticRetry(Attempts = 3)]
    public Task Send(Guid topStudentId, CancellationToken cancellationToken) =>
        handler.Handle(topStudentId, cancellationToken);
}
