using Gym.Application.Common.Sms;
using Gym.Domain.Notifications;

namespace Gym.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The test host's schedulers for the messages sent one at a time (the receipt, the welcome, the welcome back, the
/// trainer's SMS, the cancelled session's, the member's after a coaching request): each
/// remembers what it was asked for and sends nothing.
/// </summary>
/// <remarks>
/// The test host runs a real Hangfire server against the test database. A message enqueued by a
/// test's sale or payment would be sent in the middle of some later test, or after the database was
/// reset. The tests call the sending handler themselves, on a clock they choose.
/// </remarks>
internal abstract class RecordingSmsJobScheduler
{
    private readonly List<(Guid SubscriptionId, DateTimeOffset? At)> _asked = [];
    private readonly Lock _lock = new();

    /// <summary>Each message asked for, oldest first: <c>At</c> is <c>null</c> for one sent at once.</summary>
    public IReadOnlyList<(Guid SubscriptionId, DateTimeOffset? At)> Asked
    {
        get
        {
            lock (_lock)
            {
                return [.. _asked];
            }
        }
    }

    public void SendNow(Guid subscriptionId)
    {
        lock (_lock)
        {
            _asked.Add((subscriptionId, null));
        }
    }

    public void SendAt(Guid subscriptionId, DateTimeOffset at)
    {
        lock (_lock)
        {
            _asked.Add((subscriptionId, at));
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _asked.Clear();
        }
    }
}

/// <summary>The receipts asked for (task 10.9).</summary>
internal sealed class RecordingSubscriptionReceiptScheduler : RecordingSmsJobScheduler, ISubscriptionReceiptScheduler;

/// <summary>The welcomes asked for (task 10.10).</summary>
internal sealed class RecordingWelcomeScheduler : RecordingSmsJobScheduler, IWelcomeScheduler;

/// <summary>The welcome backs asked for (task 10.20): <c>SubscriptionId</c> is then the check-in.</summary>
internal sealed class RecordingWelcomeBackScheduler : RecordingSmsJobScheduler, IWelcomeBackScheduler;

/// <summary>The trainer's SMS asked for (task 15.4c): <c>SubscriptionId</c> is then the request.</summary>
internal sealed class RecordingTrainerRequestSmsScheduler : RecordingSmsJobScheduler, ITrainerRequestSmsScheduler;

/// <summary>The trainer's SMS about a student's picked program (task 15.6d): <c>SubscriptionId</c> is then the pick.</summary>
internal sealed class RecordingScheduleRequestSmsScheduler : RecordingSmsJobScheduler, IScheduleRequestSmsScheduler;

/// <summary>The SMS of a month's first student (task 15.7t): <c>SubscriptionId</c> is then the place.</summary>
internal sealed class RecordingTopStudentSmsScheduler : RecordingSmsJobScheduler, ITopStudentSmsScheduler;

/// <summary>The SMS about a wallet's charge (task 18.3): <c>SubscriptionId</c> is then the charge.</summary>
internal sealed class RecordingWalletChargeSmsScheduler : RecordingSmsJobScheduler, IWalletChargeSmsScheduler;

/// <summary>
/// The cancelled session's SMS asked for (task 15.6c), named by the trainer's save and the student, as
/// the others are by one id.
/// </summary>
internal sealed class RecordingSessionCancelledSmsScheduler : ISessionCancelledSmsScheduler
{
    private readonly List<(Guid ChangeId, Guid MemberId, DateTimeOffset? At)> _asked = [];
    private readonly Lock _lock = new();

    /// <summary>Each message asked for, oldest first: <c>At</c> is <c>null</c> for one sent at once.</summary>
    public IReadOnlyList<(Guid ChangeId, Guid MemberId, DateTimeOffset? At)> Asked
    {
        get
        {
            lock (_lock)
            {
                return [.. _asked];
            }
        }
    }

    public void SendNow(Guid changeId, Guid memberId)
    {
        lock (_lock)
        {
            _asked.Add((changeId, memberId, null));
        }
    }

    public void SendAt(Guid changeId, Guid memberId, DateTimeOffset at)
    {
        lock (_lock)
        {
            _asked.Add((changeId, memberId, at));
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _asked.Clear();
        }
    }
}

/// <summary>
/// The member's SMS after a coaching request asked for (task 15.7r), named by its kind and the request.
/// </summary>
internal sealed class RecordingCoachingWelcomeSmsScheduler : ICoachingWelcomeSmsScheduler
{
    private readonly List<(NotificationKind Kind, Guid RequestId, DateTimeOffset? At)> _asked = [];
    private readonly Lock _lock = new();

    /// <summary>Each message asked for, oldest first: <c>At</c> is <c>null</c> for one sent at once.</summary>
    public IReadOnlyList<(NotificationKind Kind, Guid RequestId, DateTimeOffset? At)> Asked
    {
        get
        {
            lock (_lock)
            {
                return [.. _asked];
            }
        }
    }

    public void SendNow(NotificationKind kind, Guid requestId)
    {
        lock (_lock)
        {
            _asked.Add((kind, requestId, null));
        }
    }

    public void SendAt(NotificationKind kind, Guid requestId, DateTimeOffset at)
    {
        lock (_lock)
        {
            _asked.Add((kind, requestId, at));
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _asked.Clear();
        }
    }
}

/// <summary>
/// The broadcasts asked for (task 10.13). <see cref="Fail"/> makes the next ask throw, as a job
/// runner that cannot take it would.
/// </summary>
internal sealed class RecordingBroadcastScheduler : IBroadcastScheduler
{
    private readonly List<Guid> _asked = [];
    private readonly Lock _lock = new();

    public bool Fail { get; set; }

    public IReadOnlyList<Guid> Asked
    {
        get
        {
            lock (_lock)
            {
                return [.. _asked];
            }
        }
    }

    public void SendNow(Guid broadcastId)
    {
        if (Fail)
        {
            throw new InvalidOperationException("The job runner is down.");
        }

        lock (_lock)
        {
            _asked.Add(broadcastId);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _asked.Clear();
            Fail = false;
        }
    }
}
