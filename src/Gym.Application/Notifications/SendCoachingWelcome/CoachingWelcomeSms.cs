using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Notifications;

using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendCoachingWelcome;

/// <summary>
/// Asks for the member's SMS after they pick a trainer or ask for a renewal on the site
/// (BUSINESS_RULES.md §15, task 15.7r): at once within 08:00–22:00, otherwise at 10:00 the next
/// morning, as the trainer's SMS about a request. Called by <c>RequestTrainerHandler</c> and
/// <c>RequestRenewalHandler</c> after their transaction, only for a request they made.
/// </summary>
/// <remarks>
/// <para>
/// <b>After the commit, never inside it</b>, as for the welcome: the job must find the request.
/// </para>
/// <para>
/// <b>An SMS never fails a request.</b> The request is saved and the member sees the same words in the
/// app; if the job runner cannot take the SMS, that one is lost and logged.
/// </para>
/// </remarks>
public sealed partial class CoachingWelcomeSms(
    IAppDbContext db,
    IGymCalendar calendar,
    ICoachingWelcomeSmsScheduler scheduler,
    ILogger<CoachingWelcomeSms> logger)
{
    /// <param name="kind"><see cref="NotificationKind.CoachingWelcome"/> or <see cref="NotificationKind.RenewalWelcome"/>.</param>
    public async Task QueueAsync(NotificationKind kind, Guid requestId, CancellationToken cancellationToken)
    {
        // §10: only while it is on when the request is made; turning it on later reaches no one.
        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.For(kind).Enabled)
        {
            return;
        }

        try
        {
            Queue(kind, requestId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotQueued(logger, exception, kind, requestId);
        }
    }

    /// <summary>
    /// Now, or at 10:00 when it is outside the sending hours. The job calls it too, for an SMS whose
    /// time came while the server was down and is now outside the hours.
    /// </summary>
    public void Queue(NotificationKind kind, Guid requestId)
    {
        if (SmsSettings.DeferredToMorning(calendar.Today(), calendar.TimeOfDay()) is { } morning)
        {
            var at = TimeZoneInfo.ConvertTimeToUtc(morning, calendar.TimeZone);
            scheduler.SendAt(kind, requestId, new DateTimeOffset(at, TimeSpan.Zero));
        }
        else
        {
            scheduler.SendNow(kind, requestId);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The member's {Kind} SMS for request {RequestId} could not be queued; it will not be sent")]
    private static partial void LogNotQueued(ILogger logger, Exception exception, NotificationKind kind, Guid requestId);
}
