namespace Gym.Application.Common.Sms;

/// <summary>
/// Hands a trainer's SMS about a student's picked program to the background job runner
/// (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d), so the student who
/// sends it never waits for the provider.
/// </summary>
/// <remarks>The same as <see cref="ITrainerRequestSmsScheduler"/>: the job decides again when it runs.</remarks>
public interface IScheduleRequestSmsScheduler
{
    /// <summary>The SMS for this pick is sent as soon as a worker is free.</summary>
    void SendNow(Guid requestId);

    /// <summary>The SMS for this pick is sent at this moment (UTC), not before.</summary>
    void SendAt(Guid requestId, DateTimeOffset at);
}
