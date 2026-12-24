using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Domain.Notifications;

using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendWalletChargeSms;

/// <summary>
/// Asks for the member's SMS when their wallet is charged at the desk (BUSINESS_RULES.md §18
/// <i>The SMS for a charge</i>, task 18.3): at once within 08:00–22:00, otherwise at 10:00 the next morning.
/// Called by the charge's handler, after its transaction.
/// </summary>
/// <remarks>
/// As the subscription receipt (<c>SubscriptionReceipts</c>): after the commit, so the job finds the
/// charge and a charge rolled back leaves no message; and it never fails the charge, whose money is
/// already saved when this runs.
/// </remarks>
public sealed partial class WalletChargeSms(
    IAppDbContext db,
    IGymCalendar calendar,
    IWalletChargeSmsScheduler scheduler,
    ILogger<WalletChargeSms> logger)
{
    /// <param name="paymentId">The charge just written.</param>
    public async Task QueueAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        try
        {
            // §18: only while it is on when the charge is written; turning it on later reaches no one.
            var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
            if (settings.Enabled && settings.WalletChargeEnabled)
            {
                Queue(paymentId);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotQueued(logger, exception, paymentId);
        }
    }

    /// <summary>
    /// Now, or at 10:00 when it is outside the sending hours. The job calls it too, for a message
    /// whose time came while the server was down and is now outside the hours.
    /// </summary>
    public void Queue(Guid paymentId)
    {
        if (SmsSettings.DeferredToMorning(calendar.Today(), calendar.TimeOfDay()) is { } morning)
        {
            var at = TimeZoneInfo.ConvertTimeToUtc(morning, calendar.TimeZone);
            scheduler.SendAt(paymentId, new DateTimeOffset(at, TimeSpan.Zero));
        }
        else
        {
            scheduler.SendNow(paymentId);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The SMS about wallet charge {PaymentId} could not be queued; it will not be sent")]
    private static partial void LogNotQueued(ILogger logger, Exception exception, Guid paymentId);
}
