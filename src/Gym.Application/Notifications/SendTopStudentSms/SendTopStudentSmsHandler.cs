using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Coaching;
using Gym.Domain.Common;
using Gym.Domain.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendTopStudentSms;

/// <summary>
/// Sends one SMS to a month's first student (BUSINESS_RULES.md §15 <i>The month's top students</i>,
/// task 15.7t), asked for by <see cref="TopStudentSms"/>. Built as the trainer's SMS about a
/// student's pick (task 15.6d).
/// </summary>
/// <remarks>
/// <para>
/// <b>Everything is checked again here.</b> The job runs hours after the announcement (at 10:00),
/// and by then the Owner may have turned the SMS off or the member may have been deactivated. The
/// member's «دیدم» on the home card does not stop it: the card and the SMS are two ways of telling.
/// </para>
/// <para>
/// <b>Written, then sent.</b> The row is saved <c>Pending</c> before the request, and the unique
/// index on member, trainer and month refuses a second one.
/// </para>
/// <para>No HTTP endpoint calls this; Gym.Infrastructure/Jobs runs it with Hangfire, one at a time.</para>
/// </remarks>
public sealed partial class SendTopStudentSmsHandler(
    IAppDbContext db,
    IGymCalendar calendar,
    TimeProvider time,
    ISmsSender sender,
    SmsRetrySchedule retries,
    TopStudentSms topStudentSms,
    ILogger<SendTopStudentSmsHandler> logger)
{
    private const NotificationKind Kind = NotificationKind.TopStudent;

    public async Task<TopStudentSmsOutcome> Handle(Guid topStudentId, CancellationToken cancellationToken)
    {
        var outcome = await SendAsync(topStudentId, cancellationToken);
        LogOutcome(logger, topStudentId, outcome);

        return outcome;
    }

    private async Task<TopStudentSmsOutcome> SendAsync(Guid topStudentId, CancellationToken cancellationToken)
    {
        var place = await db.MonthlyTopStudents.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == topStudentId, cancellationToken);
        if (place is null || place.Place != 1)
        {
            return TopStudentSmsOutcome.NoLongerDue;
        }

        var monthStartsOn = new JalaliMonth(place.Year, place.Month).FirstDay;

        // These jobs run one at a time, so a row found Pending was left by a job that stopped.
        var written = await db.Notifications
            .SingleOrDefaultAsync(
                notification => notification.Kind == Kind
                    && notification.MemberId == place.MemberId
                    && notification.TrainerId == place.TrainerId
                    && notification.ReportDate == monthStartsOn,
                cancellationToken);
        if (written is not null)
        {
            if (written.MarkInterrupted().IsFailure)
            {
                return TopStudentSmsOutcome.AlreadyWritten;
            }

            await db.SaveChangesAsync(cancellationToken);
            return TopStudentSmsOutcome.Interrupted;
        }

        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.TopStudentEnabled)
        {
            return TopStudentSmsOutcome.Off;
        }

        // A job whose time came while the server was down may run at night: it waits for 10:00.
        if (!SmsSettings.IsWithinSendingHours(Kind, calendar.TimeOfDay()))
        {
            topStudentSms.Queue(topStudentId);
            return TopStudentSmsOutcome.Deferred;
        }

        if (await BuildAsync(place, monthStartsOn, cancellationToken) is not { } notification)
        {
            return TopStudentSmsOutcome.NoLongerDue;
        }

        if (!await TryWriteAsync(notification, cancellationToken))
        {
            return TopStudentSmsOutcome.AlreadyWritten;
        }

        return await SendWithRetriesAsync(notification, cancellationToken);
    }

    /// <summary>The message, or <c>null</c> when the member is no longer active.</summary>
    private async Task<Notification?> BuildAsync(MonthlyTopStudent place, DateOnly monthStartsOn, CancellationToken cancellationToken)
    {
        var member = await db.Members.AsNoTracking()
            .Where(row => row.Id == place.MemberId)
            .Select(row => new { row.FullName, row.PhoneNumber, row.IsActive })
            .SingleAsync(cancellationToken);
        if (!member.IsActive)
        {
            return null;
        }

        var trainerName = await db.Trainers.AsNoTracking()
            .Where(row => row.Id == place.TrainerId)
            .Select(row => row.FullName)
            .SingleAsync(cancellationToken);

        return Notification.ForTopStudent(
            place.MemberId,
            place.TrainerId,
            monthStartsOn,
            member.PhoneNumber,
            SmsText.ForTopStudent(member.FullName, trainerName, place.Month, place.Percent));
    }

    /// <summary>Saves the row before its request. <c>false</c> when this month's is already there.</summary>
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
    private async Task<TopStudentSmsOutcome> SendWithRetriesAsync(Notification notification, CancellationToken cancellationToken)
    {
        var attemptsMade = 1;
        var outcome = await SmsRequest.SendAsync(db, sender, time, notification);

        while (outcome == SmsSendOutcome.RetryableFailure)
        {
            if (retries.NextDelay(attemptsMade, calendar.TimeOfDay(), Kind) is not { } delay)
            {
                notification.GiveUp();
                await db.SaveChangesAsync(CancellationToken.None);
                return TopStudentSmsOutcome.Failed;
            }

            await Task.Delay(delay, time, cancellationToken);
            attemptsMade++;
            outcome = await SmsRequest.SendAsync(db, sender, time, notification);
        }

        return outcome switch
        {
            SmsSendOutcome.Sent => TopStudentSmsOutcome.Sent,
            SmsSendOutcome.Unknown => TopStudentSmsOutcome.Unknown,
            _ => TopStudentSmsOutcome.Failed,
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS for the month's first student {TopStudentId}: {Outcome}")]
    private static partial void LogOutcome(ILogger logger, Guid topStudentId, TopStudentSmsOutcome outcome);
}
