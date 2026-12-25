using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.OnlinePayments.SettleOnlinePayments;

/// <summary>
/// The background job that settles the online payments nobody came back from (BUSINESS_RULES.md §17,
/// ADR 0012): the member paid and closed the browser, the network dropped, or the app stopped half
/// way. No HTTP endpoint calls this; Gym.Infrastructure/Jobs schedules it with Hangfire.
/// </summary>
/// <remarks>
/// <para>
/// It runs whether or not buying is open: closing it stops new purchases, not money already on its
/// way. With nothing waiting it asks the gateway nothing.
/// </para>
/// <para>
/// <b>Two paces.</b> Money waits only minutes to be verified, so the last hour's payments are asked
/// about every two minutes. An older one is nearly always a page nobody finished, or an outage: every
/// quarter of an hour is enough, and does not ask the gateway the same thing 700 times a day.
/// </para>
/// </remarks>
public sealed partial class SettleOnlinePaymentsHandler(
    IAppDbContext db, OnlinePaymentSettler settler, TimeProvider time, ILogger<SettleOnlinePaymentsHandler> logger)
{
    /// <summary>Left alone at first: the member is typing their card number, and their return settles it at once.</summary>
    public static readonly TimeSpan FirstLookAfter = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long a payment is new. A failed one is still asked about for as long: the bank's page lets a
    /// member try again after a refusal, and that second try may be paid without a return.
    /// </summary>
    public static readonly TimeSpan NewFor = TimeSpan.FromHours(1);

    /// <summary>
    /// How long one run goes on asking. A gateway that hangs keeps each question for up to 15 seconds,
    /// and the app has two workers for all its jobs: the run ends well before the next one starts.
    /// </summary>
    public static readonly TimeSpan RunFor = TimeSpan.FromSeconds(45);

    /// <summary>
    /// One run's most. First the ones the gym said yes to, whose money may be here already; then the
    /// newest, so that an old one the gateway no longer answers about does not keep a new one from its
    /// turn. Above the 180 that one address can start in an hour.
    /// </summary>
    public const int BatchSize = 200;

    /// <param name="older">The payments that are no longer new, instead of the new ones.</param>
    public async Task Handle(bool older, CancellationToken cancellationToken)
    {
        var run = time.GetTimestamp();
        var now = time.GetUtcNow();
        var newSince = now - NewFor;
        var startedBefore = now - FirstLookAfter;

        var candidates = db.OnlinePayments.AsNoTracking();
        candidates = older
            ? candidates.Where(row => row.StartedAt <= newSince && row.Status == OnlinePaymentStatus.Open)
            : candidates.Where(row => row.StartedAt > newSince && row.StartedAt <= startedBefore
                && (row.Status == OnlinePaymentStatus.Open
                    || (row.Status == OnlinePaymentStatus.Failed && row.Authority != null)));

        var waiting = await candidates
            .OrderByDescending(row => row.AcceptedAt != null)
            .ThenByDescending(row => row.StartedAt)
            .Select(row => row.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var id in waiting)
        {
            if (time.GetElapsedTime(run) >= RunFor)
            {
                LogCutShort(logger, waiting.Count);
                break;
            }

            try
            {
                await settler.SettleAsync(id, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One that cannot be settled must not keep the others' money waiting.
                LogNotSettled(logger, exception, id);
            }

            db.ChangeTracker.Clear();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The gateway answers too slowly to ask about all {Waiting} waiting online payments in one run; the oldest wait for a faster one")]
    private static partial void LogCutShort(ILogger logger, int waiting);

    [LoggerMessage(Level = LogLevel.Error, Message = "Online payment {OnlinePaymentId} could not be settled; the next run tries again")]
    private static partial void LogNotSettled(ILogger logger, Exception exception, Guid onlinePaymentId);
}
