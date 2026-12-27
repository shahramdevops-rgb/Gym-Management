using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Discounts;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.Broadcasts;

/// <summary>
/// What sending a broadcast and continuing one share (BUSINESS_RULES.md §10 <i>The broadcast</i>):
/// the checks before it may go, and handing it to the job.
/// </summary>
public sealed partial class BroadcastSending(
    IAppDbContext db,
    IGymCalendar calendar,
    TimeProvider time,
    IBroadcastScheduler scheduler,
    ILogger<BroadcastSending> logger)
{
    private const NotificationKind Kind = NotificationKind.Broadcast;

    /// <summary>
    /// The broadcast as it was written, not saved: its text, its group and the discount code it brings are
    /// right, and the code still works. The same for the confirmation's figures and for the send.
    /// </summary>
    public async Task<Result<SmsBroadcast>> DraftAsync(IBroadcastDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var group = BroadcastGroup.Create(draft.Audience, draft.EndedWithinDays, draft.MemberId);
        if (group.IsFailure)
        {
            return Result.Failure<SmsBroadcast>(group.Error);
        }

        DiscountCode? code = null;
        if (draft.DiscountCodeId is { } codeId)
        {
            code = await db.DiscountCodes.AsNoTracking().SingleOrDefaultAsync(row => row.Id == codeId, cancellationToken);
            if (code is null)
            {
                return Result.Failure<SmsBroadcast>(DiscountErrors.CodeNotFound);
            }
        }

        var created = SmsBroadcast.Create(draft.Text ?? string.Empty, group.Value, code, calendar.Today());

        return created.IsSuccess && await CheckCodeAsync(created.Value, cancellationToken) is { } notWorking
            ? Result.Failure<SmsBroadcast>(notWorking)
            : created;
    }

    /// <summary>Why the code it brings no longer works; <c>null</c> when it does, or it brings none.</summary>
    public async Task<Error?> CheckCodeAsync(SmsBroadcast broadcast, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(broadcast);

        return broadcast.DiscountCodeId is { } codeId
            ? await DiscountRules.WhyNotToTellAsync(db, codeId, calendar.Today(), time.GetUtcNow(), cancellationToken)
            : null;
    }

    /// <summary>The switches, then the hours: <c>null</c> when a broadcast may go now.</summary>
    public async Task<Error?> CheckCanSendAsync(CancellationToken cancellationToken)
    {
        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.BroadcastEnabled)
        {
            return SmsBroadcastErrors.Off;
        }

        return SmsSettings.IsWithinSendingHours(Kind, calendar.TimeOfDay())
            ? null
            : NotificationErrors.OutsideSendingHours;
    }

    /// <summary>
    /// Whether one is sending now. The partial unique index is what really holds one at a time; this
    /// only answers before the save, with the same code.
    /// </summary>
    public Task<bool> AnySendingAsync(CancellationToken cancellationToken) =>
        db.SmsBroadcasts.AnyAsync(broadcast => broadcast.Status == BroadcastStatus.Sending, cancellationToken);

    /// <summary>
    /// Hands the saved broadcast to the job. If the job runner cannot take it, the broadcast is
    /// stopped at once, so it does not hold the one sending place, and the Owner can continue it.
    /// </summary>
    public async Task StartAsync(SmsBroadcast broadcast)
    {
        ArgumentNullException.ThrowIfNull(broadcast);

        try
        {
            scheduler.SendNow(broadcast.Id);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotQueued(logger, exception, broadcast.Id);
            broadcast.Stop(BroadcastStopReason.Error, time.GetUtcNow());
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Broadcast {BroadcastId} could not be queued; it is stopped")]
    private static partial void LogNotQueued(ILogger logger, Exception exception, Guid broadcastId);
}
