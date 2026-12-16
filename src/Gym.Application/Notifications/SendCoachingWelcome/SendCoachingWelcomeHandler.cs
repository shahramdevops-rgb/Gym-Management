using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Coaching;
using Gym.Domain.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendCoachingWelcome;

/// <summary>
/// Sends one member's SMS after they picked a trainer («ثبت انتخاب مربی») or asked their trainer for a
/// renewal («ثبت درخواست تمدید») on the site (BUSINESS_RULES.md §15, task 15.7r), asked for by
/// <see cref="CoachingWelcomeSms"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Everything is checked again here</b>, as for the trainer's SMS about a request: the job may run
/// hours after the request (one made at 23:00 goes at 10:00), and by then the Owner may have turned the
/// SMS off, the member may have taken the request back, or the trainer may have answered it. Only a
/// request still waiting is worth an SMS.
/// </para>
/// <para>
/// <b>Written, then sent, like the welcome.</b> The row is saved <c>Pending</c> before the request,
/// and the unique index on the kind, member, trainer and day refuses a second one: asking again that
/// day, after taking a request back, costs nothing more.
/// </para>
/// <para>
/// No HTTP endpoint calls this; Gym.Infrastructure/Jobs runs it with Hangfire, one at a time.
/// </para>
/// </remarks>
public sealed partial class SendCoachingWelcomeHandler(
    IAppDbContext db,
    IGymCalendar calendar,
    TimeProvider time,
    ISmsSender sender,
    SmsRetrySchedule retries,
    CoachingWelcomeSms coachingWelcomeSms,
    ILogger<SendCoachingWelcomeHandler> logger)
{
    /// <param name="kind"><see cref="NotificationKind.CoachingWelcome"/> for a trainer request, <see cref="NotificationKind.RenewalWelcome"/> for a renewal request.</param>
    public async Task<CoachingWelcomeOutcome> Handle(NotificationKind kind, Guid requestId, CancellationToken cancellationToken)
    {
        if (kind is not (NotificationKind.CoachingWelcome or NotificationKind.RenewalWelcome))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only the two welcomes of a coaching request.");
        }

        var outcome = await SendAsync(kind, requestId, cancellationToken);
        LogOutcome(logger, kind, requestId, outcome);

        return outcome;
    }

    private async Task<CoachingWelcomeOutcome> SendAsync(NotificationKind kind, Guid requestId, CancellationToken cancellationToken)
    {
        if (await RequestAsync(kind, requestId, cancellationToken) is not { } request)
        {
            return CoachingWelcomeOutcome.NoLongerDue;
        }

        // These jobs run one at a time, so a row found Pending was left by a job that stopped.
        var written = await db.Notifications
            .SingleOrDefaultAsync(
                notification => notification.Kind == kind
                    && notification.MemberId == request.MemberId
                    && notification.TrainerId == request.TrainerId
                    && notification.ReportDate == request.RequestedOn,
                cancellationToken);
        if (written is not null)
        {
            if (written.MarkInterrupted().IsFailure)
            {
                return CoachingWelcomeOutcome.AlreadyWritten;
            }

            await db.SaveChangesAsync(cancellationToken);
            return CoachingWelcomeOutcome.Interrupted;
        }

        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.For(kind).Enabled)
        {
            return CoachingWelcomeOutcome.Off;
        }

        // A job whose time came while the server was down may run at night: it waits for 10:00.
        if (!SmsSettings.IsWithinSendingHours(kind, calendar.TimeOfDay()))
        {
            coachingWelcomeSms.Queue(kind, requestId);
            return CoachingWelcomeOutcome.Deferred;
        }

        if (await BuildAsync(kind, request, cancellationToken) is not { } notification)
        {
            return CoachingWelcomeOutcome.NoLongerDue;
        }

        if (!await TryWriteAsync(notification, cancellationToken))
        {
            return CoachingWelcomeOutcome.AlreadyWritten;
        }

        return await SendWithRetriesAsync(kind, notification, cancellationToken);
    }

    /// <summary>The request as both kinds see it: who asked whom, on which day, and whether it still waits.</summary>
    private sealed record Request(Guid MemberId, Guid TrainerId, DateOnly RequestedOn, bool Waiting);

    private async Task<Request?> RequestAsync(NotificationKind kind, Guid requestId, CancellationToken cancellationToken)
    {
        if (kind == NotificationKind.CoachingWelcome)
        {
            return await db.TrainerRequests.AsNoTracking()
                .Where(request => request.Id == requestId)
                .Select(request => new Request(
                    request.MemberId, request.TrainerId, request.RequestedOn, request.Status == TrainerRequestStatus.Pending))
                .SingleOrDefaultAsync(cancellationToken);
        }

        // Ending the link closes a waiting renewal request (§15), so «still waiting» covers the link too.
        return await db.RenewalRequests.AsNoTracking()
            .Where(request => request.Id == requestId)
            .Join(
                db.TrainerLinks,
                request => request.LinkId,
                link => link.Id,
                (request, link) => new Request(
                    link.MemberId, link.TrainerId, request.RequestedOn, request.Status == RenewalRequestStatus.Pending))
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>The message, or <c>null</c> when it is no longer due.</summary>
    private async Task<Notification?> BuildAsync(NotificationKind kind, Request request, CancellationToken cancellationToken)
    {
        if (!request.Waiting)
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
            .Select(row => new { row.FullName, row.PhoneNumber, row.IsActive })
            .SingleAsync(cancellationToken);
        if (!member.IsActive)
        {
            return null;
        }

        var text = kind == NotificationKind.CoachingWelcome
            ? SmsText.ForCoachingWelcome(member.FullName, trainer.FullName)
            : SmsText.ForRenewalWelcome(member.FullName, trainer.FullName);

        return Notification.ForCoachingWelcome(
            kind, request.MemberId, request.TrainerId, request.RequestedOn, member.PhoneNumber, text);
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
    private async Task<CoachingWelcomeOutcome> SendWithRetriesAsync(
        NotificationKind kind, Notification notification, CancellationToken cancellationToken)
    {
        var attemptsMade = 1;
        var outcome = await SmsRequest.SendAsync(db, sender, time, notification);

        while (outcome == SmsSendOutcome.RetryableFailure)
        {
            if (retries.NextDelay(attemptsMade, calendar.TimeOfDay(), kind) is not { } delay)
            {
                notification.GiveUp();
                await db.SaveChangesAsync(CancellationToken.None);
                return CoachingWelcomeOutcome.Failed;
            }

            await Task.Delay(delay, time, cancellationToken);
            attemptsMade++;
            outcome = await SmsRequest.SendAsync(db, sender, time, notification);
        }

        return outcome switch
        {
            SmsSendOutcome.Sent => CoachingWelcomeOutcome.Sent,
            SmsSendOutcome.Unknown => CoachingWelcomeOutcome.Unknown,
            _ => CoachingWelcomeOutcome.Failed,
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Member's {Kind} SMS for request {RequestId}: {Outcome}")]
    private static partial void LogOutcome(ILogger logger, NotificationKind kind, Guid requestId, CoachingWelcomeOutcome outcome);
}
