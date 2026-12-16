using Gym.Domain.Notifications;

namespace Gym.Application.Common.Sms;

/// <summary>
/// Hands the member's SMS after a coaching request (BUSINESS_RULES.md §15, task 15.7r) to the
/// background job runner, so the member who pressed «انتخاب مربی» or «درخواست تمدید» never waits for
/// the provider.
/// </summary>
/// <remarks>
/// The same as <see cref="ITrainerRequestSmsScheduler"/>: kept by the job runner in the database, so an
/// SMS waiting for 10:00 outlives a restart, and the job decides again when it runs. One scheduler for
/// both kinds: <paramref name="kind"/> says which request <paramref name="requestId"/> names.
/// </remarks>
public interface ICoachingWelcomeSmsScheduler
{
    /// <summary>The SMS for this request is sent as soon as a worker is free.</summary>
    /// <param name="kind"><see cref="NotificationKind.CoachingWelcome"/> (a trainer request) or <see cref="NotificationKind.RenewalWelcome"/> (a renewal request).</param>
    void SendNow(NotificationKind kind, Guid requestId);

    /// <summary>The SMS for this request is sent at this moment (UTC), not before.</summary>
    void SendAt(NotificationKind kind, Guid requestId, DateTimeOffset at);
}
