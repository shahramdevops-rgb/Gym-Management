using Gym.Application.Common.Sms;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// Each trainer's SMS about a student's picked program as a Hangfire background job
/// (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d): enqueued for now,
/// or scheduled for 10:00, like the SMS about a request to be a trainer.
/// </summary>
public sealed class HangfireScheduleRequestSmsScheduler(IBackgroundJobClient jobs) : IScheduleRequestSmsScheduler
{
    public void SendNow(Guid requestId) =>
        jobs.Enqueue<ScheduleRequestSmsJob>(job => job.Send(requestId, CancellationToken.None));

    public void SendAt(Guid requestId, DateTimeOffset at) =>
        jobs.Schedule<ScheduleRequestSmsJob>(job => job.Send(requestId, CancellationToken.None), at);
}
