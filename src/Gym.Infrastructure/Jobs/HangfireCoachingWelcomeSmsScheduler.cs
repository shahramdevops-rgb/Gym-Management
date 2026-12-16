using Gym.Application.Common.Sms;
using Gym.Domain.Notifications;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// Each member's SMS after a coaching request as a Hangfire background job (BUSINESS_RULES.md §15, task
/// 15.7r): enqueued for now, or scheduled for 10:00, like the trainer's SMS about a request.
/// </summary>
public sealed class HangfireCoachingWelcomeSmsScheduler(IBackgroundJobClient jobs) : ICoachingWelcomeSmsScheduler
{
    public void SendNow(NotificationKind kind, Guid requestId) =>
        jobs.Enqueue<CoachingWelcomeSmsJob>(job => job.Send(kind, requestId, CancellationToken.None));

    public void SendAt(NotificationKind kind, Guid requestId, DateTimeOffset at) =>
        jobs.Schedule<CoachingWelcomeSmsJob>(job => job.Send(kind, requestId, CancellationToken.None), at);
}
