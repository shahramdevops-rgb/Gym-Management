using Gym.Application.Common.Sms;

using Hangfire;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// Each SMS of a month's first student as a Hangfire background job (BUSINESS_RULES.md §15 <i>The
/// month's top students</i>, task 15.7t): scheduled for 10:00 after the night's announcement, or
/// enqueued for now, like the trainer's SMS about a student's pick.
/// </summary>
public sealed class HangfireTopStudentSmsScheduler(IBackgroundJobClient jobs) : ITopStudentSmsScheduler
{
    public void SendNow(Guid topStudentId) =>
        jobs.Enqueue<TopStudentSmsJob>(job => job.Send(topStudentId, CancellationToken.None));

    public void SendAt(Guid topStudentId, DateTimeOffset at) =>
        jobs.Schedule<TopStudentSmsJob>(job => job.Send(topStudentId, CancellationToken.None), at);
}
