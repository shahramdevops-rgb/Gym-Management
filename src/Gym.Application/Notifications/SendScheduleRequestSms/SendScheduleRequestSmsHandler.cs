using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Bookings;
using Gym.Domain.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendScheduleRequestSms;

/// <summary>
/// Sends one trainer's SMS about a student's picked program (BUSINESS_RULES.md §15 <i>The student
/// picks their sessions</i>, task 15.6d), asked for by <see cref="ScheduleRequestSms"/>. Built as
/// the SMS about a request to be a trainer (task 15.4c).
/// </summary>
/// <remarks>
/// <para>
/// <b>Everything is checked again here.</b> The job may run hours after the pick (one sent at 23:00
/// goes at 10:00), and by then the Owner may have turned the SMS off, the student may have taken it
/// back or picked again, or the trainer may have answered it in the app. Only a pick still waiting
/// is worth an SMS.
/// </para>
/// <para>
/// <b>Written, then sent.</b> The row is saved <c>Pending</c> before the request, and the unique
/// index on member, trainer and day refuses a second one: a student who picks again that day reaches
/// the trainer in the app only.
/// </para>
/// <para>No HTTP endpoint calls this; Gym.Infrastructure/Jobs runs it with Hangfire, one at a time.</para>
/// </remarks>
public sealed partial class SendScheduleRequestSmsHandler(
    IAppDbContext db,
    IGymCalendar calendar,
    TimeProvider time,
    ISmsSender sender,
    SmsRetrySchedule retries,
    ScheduleRequestSms scheduleRequestSms,
    ILogger<SendScheduleRequestSmsHandler> logger)
{
    private const NotificationKind Kind = NotificationKind.ScheduleRequest;

    public async Task<ScheduleRequestSmsOutcome> Handle(Guid requestId, CancellationToken cancellationToken)
    {
        var outcome = await SendAsync(requestId, cancellationToken);
        LogOutcome(logger, requestId, outcome);

        return outcome;
    }

    private async Task<ScheduleRequestSmsOutcome> SendAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var request = await db.ScheduleRequests.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == requestId, cancellationToken);
        if (request is null)
        {
            return ScheduleRequestSmsOutcome.NoLongerDue;
        }

        // These jobs run one at a time, so a row found Pending was left by a job that stopped.
        var written = await db.Notifications
            .SingleOrDefaultAsync(
                notification => notification.Kind == Kind
                    && notification.MemberId == request.MemberId
                    && notification.TrainerId == request.TrainerId
                    && notification.ReportDate == request.RequestedOn,
                cancellationToken);
        if (written is not null)
        {
            if (written.MarkInterrupted().IsFailure)
            {
                return ScheduleRequestSmsOutcome.AlreadyWritten;
            }

            await db.SaveChangesAsync(cancellationToken);
            return ScheduleRequestSmsOutcome.Interrupted;
        }

        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.ScheduleRequestEnabled)
        {
            return ScheduleRequestSmsOutcome.Off;
        }

        // A job whose time came while the server was down may run at night: it waits for 10:00.
        if (!SmsSettings.IsWithinSendingHours(Kind, calendar.TimeOfDay()))
        {
            scheduleRequestSms.Queue(requestId);
            return ScheduleRequestSmsOutcome.Deferred;
        }

        if (await BuildAsync(request, cancellationToken) is not { } notification)
        {
            return ScheduleRequestSmsOutcome.NoLongerDue;
        }

        if (!await TryWriteAsync(notification, cancellationToken))
        {
            return ScheduleRequestSmsOutcome.AlreadyWritten;
        }

        return await SendWithRetriesAsync(notification, cancellationToken);
    }

    /// <summary>The message, or <c>null</c> when it is no longer due.</summary>
    private async Task<Notification?> BuildAsync(ScheduleRequest request, CancellationToken cancellationToken)
    {
        if (!request.IsWaiting)
        {
            return null;
        }

        var trainer = await db.Trainers.AsNoTracking().Include(row => row.Periods)
            .SingleAsync(row => row.Id == request.TrainerId, cancellationToken);
        if (!trainer.IsActive)
        {
            return null;
        }

        var member = await db.Members.AsNoTracking()
            .Where(row => row.Id == request.MemberId)
            .Select(row => new { row.FullName, row.IsActive })
            .SingleAsync(cancellationToken);
        if (!member.IsActive)
        {
            return null;
        }

        return Notification.ForScheduleRequest(
            request.MemberId,
            request.TrainerId,
            request.RequestedOn,
            trainer.PhoneNumber,
            SmsText.ForScheduleRequest(trainer.FullName, member.FullName));
    }

    /// <summary>Saves the row before its request. <c>false</c> when today's is already there.</summary>
    private async Task<bool> TryWriteAsync(Notification notification, CancellationToken cancellationToken)
    {
        db.Notifications.Add(notification);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (UniqueConstraintException)
        {
            db.Notifications.Remove(notification);
            return false;
        }
    }

    /// <summary>A failure that may pass is tried again, as for the welcome, while the tries and the hours last.</summary>
    private async Task<ScheduleRequestSmsOutcome> SendWithRetriesAsync(Notification notification, CancellationToken cancellationToken)
    {
        var attemptsMade = 1;
        var outcome = await SmsRequest.SendAsync(db, sender, time, notification);

        while (outcome == SmsSendOutcome.RetryableFailure)
        {
            if (retries.NextDelay(attemptsMade, calendar.TimeOfDay(), Kind) is not { } delay)
            {
                notification.GiveUp();
                await db.SaveChangesAsync(CancellationToken.None);
                return ScheduleRequestSmsOutcome.Failed;
            }

            await Task.Delay(delay, time, cancellationToken);
            attemptsMade++;
            outcome = await SmsRequest.SendAsync(db, sender, time, notification);
        }

        return outcome switch
        {
            SmsSendOutcome.Sent => ScheduleRequestSmsOutcome.Sent,
            SmsSendOutcome.Unknown => ScheduleRequestSmsOutcome.Unknown,
            _ => ScheduleRequestSmsOutcome.Failed,
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Trainer's SMS for the picked program {RequestId}: {Outcome}")]
    private static partial void LogOutcome(ILogger logger, Guid requestId, ScheduleRequestSmsOutcome outcome);
}
