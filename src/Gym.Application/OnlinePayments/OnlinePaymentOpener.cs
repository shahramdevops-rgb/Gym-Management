using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Domain.Common;
using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// Opens a payment at the gateway for something a member is about to pay: a plan (BUSINESS_RULES.md §17)
/// or a charge of their wallet (§18). Whether they may is the caller's to check first.
/// </summary>
public sealed class OnlinePaymentOpener(IAppDbContext db, IPaymentGateway gateway, TimeProvider time)
{
    /// <param name="description">What the member reads on the gateway's page. Nothing about who they are goes with it.</param>
    /// <returns>Where the member's browser goes to pay.</returns>
    public async Task<Result<string>> OpenAsync(OnlinePayment payment, string description, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);

        // Saved before the gateway hears of it, so there is no payment there the gym has no row for.
        db.OnlinePayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        var opened = await gateway.StartAsync(
            new GatewayPaymentRequest(payment.Id, payment.Amount, description), cancellationToken);
        if (opened is not { Authority: { } authority, PayUrl: { } payUrl })
        {
            payment.MarkFailed(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);

            return Result.Failure<string>(OnlinePaymentErrors.GatewayUnavailable);
        }

        payment.SendToBank(authority);
        await db.SaveChangesAsync(cancellationToken);

        return payUrl;
    }
}
