using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Notifications;

using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendTopStudentSms;

/// <summary>
/// Asks for the SMS of a month's first student (BUSINESS_RULES.md §15 <i>The month's top
/// students</i>, task 15.7t): the announcement runs at night, so it goes at 10:00 that morning;
/// within 08:00–22:00 (a run made up later in the day) at once. Called by
/// <c>AnnounceTopStudentsHandler</c> after its transaction.
/// </summary>
/// <remarks>
/// <para><b>After the commit, never inside it</b>, as for a student's pick: the job must find the place.</para>
/// <para>
/// <b>An SMS never fails the announcement.</b> The places are kept and the member sees theirs in the
/// app; if the job runner cannot take the SMS, that one is lost and logged.
/// </para>
/// </remarks>
public sealed partial class TopStudentSms(
    IAppDbContext db,
    IGymCalendar calendar,
    ITopStudentSmsScheduler scheduler,
    ILogger<TopStudentSms> logger)
{
    /// <param name="topStudentIds">The first places just kept: one, or more when students share it.</param>
    public async Task QueueAsync(IReadOnlyCollection<Guid> topStudentIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topStudentIds);
        if (topStudentIds.Count == 0)
        {
            return;
        }

        // §10: only while it is on when the month is announced; turning it on later reaches no one.
        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.TopStudentEnabled)
        {
            return;
        }

        foreach (var topStudentId in topStudentIds)
        {
            try
            {
                Queue(topStudentId);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogNotQueued(logger, exception, topStudentId);
            }
        }
    }

    /// <summary>
    /// Now, or at 10:00 when it is outside the sending hours. The job calls it too, for an SMS whose
    /// time came while the server was down and is now outside the hours.
    /// </summary>
    public void Queue(Guid topStudentId)
    {
        if (SmsSettings.DeferredToMorning(calendar.Today(), calendar.TimeOfDay()) is { } morning)
        {
            var at = TimeZoneInfo.ConvertTimeToUtc(morning, calendar.TimeZone);
            scheduler.SendAt(topStudentId, new DateTimeOffset(at, TimeSpan.Zero));
        }
        else
        {
            scheduler.SendNow(topStudentId);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The SMS for the month's first student {TopStudentId} could not be queued; it will not be sent")]
    private static partial void LogNotQueued(ILogger logger, Exception exception, Guid topStudentId);
}
