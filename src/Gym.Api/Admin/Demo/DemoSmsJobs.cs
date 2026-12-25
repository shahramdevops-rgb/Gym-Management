using Gym.Application.Common.Sms;
using Gym.Domain.Notifications;

namespace Gym.Api.Admin.Demo;

/// <summary>
/// The receipts (task 10.9), welcomes (task 10.10), welcome backs (task 10.20) and wallet charges (task
/// 18.3) <c>admin seed-demo</c> was asked for, kept until the seeder sends them on its own clock. Hangfire would run them at the real
/// time, after the demo is over, so the seeder sends each one itself: at once after the sale or payment
/// that asked for it, at its 10:00, or half an hour after the check-in.
/// </summary>
public sealed class DemoSmsJobs : ISubscriptionReceiptScheduler, IWelcomeScheduler, IWelcomeBackScheduler, IWalletChargeSmsScheduler
{
    /// <summary>
    /// Id: the subscription for a receipt or a welcome, the check-in for a welcome back, the payment for a
    /// wallet's charge.
    /// </summary>
    private readonly List<(NotificationKind Kind, Guid Id, DateTimeOffset? At)> _waiting = [];

    void ISubscriptionReceiptScheduler.SendNow(Guid subscriptionId) =>
        _waiting.Add((NotificationKind.SubscriptionReceipt, subscriptionId, null));

    void ISubscriptionReceiptScheduler.SendAt(Guid subscriptionId, DateTimeOffset at) =>
        _waiting.Add((NotificationKind.SubscriptionReceipt, subscriptionId, at));

    void IWelcomeScheduler.SendNow(Guid subscriptionId) =>
        _waiting.Add((NotificationKind.Welcome, subscriptionId, null));

    void IWelcomeScheduler.SendAt(Guid subscriptionId, DateTimeOffset at) =>
        _waiting.Add((NotificationKind.Welcome, subscriptionId, at));

    void IWelcomeBackScheduler.SendAt(Guid attendanceId, DateTimeOffset at) =>
        _waiting.Add((NotificationKind.WelcomeBack, attendanceId, at));

    void IWalletChargeSmsScheduler.SendNow(Guid paymentId) =>
        _waiting.Add((NotificationKind.WalletCharge, paymentId, null));

    void IWalletChargeSmsScheduler.SendAt(Guid paymentId, DateTimeOffset at) =>
        _waiting.Add((NotificationKind.WalletCharge, paymentId, at));

    /// <summary>
    /// The messages due by <paramref name="now"/>, oldest time first, taken off the list. One asked for
    /// at once is due at the moment it was asked, given as <paramref name="now"/>.
    /// </summary>
    public List<(NotificationKind Kind, Guid Id, DateTimeOffset At)> TakeDue(DateTimeOffset now)
    {
        var due = _waiting
            .Where(job => job.At is null || job.At <= now)
            .Select(job => (job.Kind, job.Id, At: job.At ?? now))
            .OrderBy(job => job.At)
            .ToList();

        _waiting.RemoveAll(job => job.At is null || job.At <= now);

        return due;
    }
}
