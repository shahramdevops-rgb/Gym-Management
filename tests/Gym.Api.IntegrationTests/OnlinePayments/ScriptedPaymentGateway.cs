using Gym.Application.Common.Gateway;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// A gateway that answers what the test scripts, for what <c>FakePaymentGateway</c> never does: not
/// starting a payment, refusing a verification, failing outright. Keeps what it was asked to start.
/// </summary>
internal sealed class ScriptedPaymentGateway : IPaymentGateway
{
    public Func<GatewayPaymentRequest, GatewayStart> OnStart { get; init; } = _ => GatewayStart.NotStarted;

    public Func<string, GatewayPaymentState> OnAsk { get; init; } = _ => GatewayPaymentState.Unknown;

    public Func<string, GatewayVerification> OnVerify { get; init; } = _ => GatewayVerification.NotVerified;

    public List<GatewayPaymentRequest> Started { get; } = [];

    public List<string> Asked { get; } = [];

    public Task<GatewayStart> StartAsync(GatewayPaymentRequest request, CancellationToken cancellationToken)
    {
        Started.Add(request);

        return Task.FromResult(OnStart(request));
    }

    public Task<GatewayPaymentState> AskAsync(string authority, CancellationToken cancellationToken)
    {
        Asked.Add(authority);

        return Task.FromResult(OnAsk(authority));
    }

    public Task<GatewayVerification> VerifyAsync(string authority, decimal amount, CancellationToken cancellationToken) =>
        Task.FromResult(OnVerify(authority));
}
