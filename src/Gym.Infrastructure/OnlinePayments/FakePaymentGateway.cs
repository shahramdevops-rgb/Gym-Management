using System.Collections.Concurrent;

using Gym.Application.Common.Gateway;

namespace Gym.Infrastructure.OnlinePayments;

/// <summary>
/// A gateway with no bank behind it, for tests and for a developer's machine: each payment waits «at
/// the bank» until <see cref="Tell"/> says what became of it. It keeps them in memory, so a restart
/// forgets them, and it never runs in Production with buying open (<see cref="OnlinePaymentOptionsValidator"/>).
/// </summary>
/// <remarks>
/// Its authorities start with «F», as Zarinpal's start with «A» and its sandbox's with «S». The member's
/// browser is sent to a page of the API's own, with «پرداخت» and «انصراف»
/// (<c>FakeBankEndpoints</c>), which exists only where this gateway may sell.
/// </remarks>
public sealed class FakePaymentGateway : IPaymentGateway
{
    /// <summary>The card every payment here is made with.</summary>
    public const string CardNumber = "603799******0000";

    /// <summary>The pretend bank's page, on the members' app's own host; the authority is added to it.</summary>
    public const string BankPath = "/api/site/fake-bank";

    private readonly ConcurrentDictionary<string, FakePayment> _payments = new(StringComparer.Ordinal);

    private long _lastReference = 1_000;

    public Task<GatewayStart> StartAsync(GatewayPaymentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var authority = $"F{Guid.NewGuid():N}";
        _payments[authority] = new FakePayment(request.Amount, GatewayPaymentState.InBank, Reference: null);

        return Task.FromResult(new GatewayStart(authority, $"{BankPath}/{authority}"));
    }

    public Task<GatewayPaymentState> AskAsync(string authority, CancellationToken cancellationToken) =>
        Task.FromResult(_payments.TryGetValue(authority, out var payment) ? payment.State : GatewayPaymentState.Unknown);

    /// <summary>As Zarinpal does: only a paid one, only for its own amount, and the same answer again afterwards.</summary>
    public Task<GatewayVerification> VerifyAsync(string authority, decimal amount, CancellationToken cancellationToken)
    {
        while (_payments.TryGetValue(authority, out var payment))
        {
            if (payment.State is not (GatewayPaymentState.Paid or GatewayPaymentState.Verified) || payment.Amount != amount)
            {
                break;
            }

            var verified = payment with
            {
                State = GatewayPaymentState.Verified,
                Reference = payment.Reference ?? Interlocked.Increment(ref _lastReference).ToString(System.Globalization.CultureInfo.InvariantCulture),
            };

            // Lost to another caller at the same moment: read its answer and give the same one.
            if (_payments.TryUpdate(authority, verified, payment))
            {
                return Task.FromResult(new GatewayVerification(true, verified.Reference, CardNumber));
            }
        }

        return Task.FromResult(GatewayVerification.NotVerified);
    }

    /// <summary>Whether this payment was started here, and since the app last started.</summary>
    public bool Knows(string authority) => _payments.ContainsKey(authority);

    /// <summary>What the bank would have said: the member paid, cancelled, or nobody can tell.</summary>
    public void Tell(string authority, GatewayPaymentState state) =>
        _payments.AddOrUpdate(
            authority,
            _ => throw new ArgumentException("No payment was started with this authority.", nameof(authority)),
            (_, payment) => payment with { State = state });

    private sealed record FakePayment(decimal Amount, GatewayPaymentState State, string? Reference);
}
