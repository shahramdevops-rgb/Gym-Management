namespace Gym.Application.Common.Gateway;

/// <summary>
/// The bank's payment page, through a company between it and the gym (BUSINESS_RULES.md §17, ADR
/// 0012: Zarinpal). Plans use it now and the shop's orders later (roadmap 16.6).
/// </summary>
/// <remarks>
/// <para>
/// <b>Three steps.</b> <see cref="StartAsync"/> opens a payment and names it with an authority; the
/// member pays it at the bank; <see cref="VerifyAsync"/> makes the money the gym's. Money not verified
/// goes back to the member, so verifying is the moment the gym says yes.
/// </para>
/// <para>
/// <b>No answer is an answer.</b> A request that failed or timed out comes back as «not known»
/// (<see cref="GatewayPaymentState.Unknown"/>, a verification that is not verified), never as an
/// exception and never as «not paid»: the money may have moved, and the caller asks again later.
/// </para>
/// </remarks>
public interface IPaymentGateway
{
    /// <summary>Opens a payment for the member to pay. Moves no money.</summary>
    Task<GatewayStart> StartAsync(GatewayPaymentRequest request, CancellationToken cancellationToken);

    /// <summary>What has become of a payment. A question only: it verifies nothing.</summary>
    Task<GatewayPaymentState> AskAsync(string authority, CancellationToken cancellationToken);

    /// <summary>
    /// Takes the money of a paid payment. Asking again for one already verified says the same, so a
    /// caller that did not hear the answer may repeat the question.
    /// </summary>
    /// <param name="amount">The amount it was started with, in Toman; the gateway refuses any other.</param>
    Task<GatewayVerification> VerifyAsync(string authority, decimal amount, CancellationToken cancellationToken);
}

/// <param name="OrderId">The gym's own id of the attempt, kept beside the payment in the gateway's panel.</param>
/// <param name="Amount">In Toman, like every amount here.</param>
/// <param name="Description">What the member reads on the payment page, in Persian.</param>
public sealed record GatewayPaymentRequest(Guid OrderId, decimal Amount, string Description);

/// <param name="Authority">The gateway's name for the payment; <c>null</c> when it was not started.</param>
/// <param name="PayUrl">Where the member's browser goes to pay it; set with <paramref name="Authority"/>.</param>
public sealed record GatewayStart(string? Authority, string? PayUrl)
{
    public static readonly GatewayStart NotStarted = new(null, null);
}

public enum GatewayPaymentState
{
    /// <summary>The gateway did not answer, or said something this app does not know.</summary>
    Unknown,

    /// <summary>The member has not finished: still at the bank, or gone.</summary>
    InBank,

    /// <summary>Paid, and waiting to be verified.</summary>
    Paid,

    /// <summary>Verified before: the money is the gym's.</summary>
    Verified,

    /// <summary>Cancelled or refused; no money was taken.</summary>
    Failed,

    /// <summary>The money went back to the member.</summary>
    Reversed,
}

/// <param name="ReferenceNumber">The bank's reference for the transaction.</param>
/// <param name="CardNumber">The card it was paid with, its middle hidden.</param>
public sealed record GatewayVerification(bool IsVerified, string? ReferenceNumber = null, string? CardNumber = null)
{
    public static readonly GatewayVerification NotVerified = new(false);
}
