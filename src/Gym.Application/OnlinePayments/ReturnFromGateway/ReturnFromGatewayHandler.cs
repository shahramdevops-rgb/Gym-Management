using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.OnlinePayments.ReturnFromGateway;

/// <summary>
/// The member's browser is back from the bank (BUSINESS_RULES.md §17, ADR 0012). Anyone can send
/// this, so it carries no trust: it only makes the gym ask the gateway now rather than at the job's
/// next turn. What the browser says about success is not even read.
/// </summary>
public sealed partial class ReturnFromGatewayHandler(
    IAppDbContext db, OnlinePaymentSettler settler, ILogger<ReturnFromGatewayHandler> logger)
{
    /// <returns>What came back, for its page in the app; <c>null</c> for an authority the gym does not know.</returns>
    public async Task<ReturnedPayment?> Handle(string? authority, CancellationToken cancellationToken)
    {
        // Nothing else is ever an authority, and Postgres refuses some of what a stranger may type.
        if (string.IsNullOrEmpty(authority)
            || authority.Length > OnlinePayment.AuthorityMaxLength
            || !authority.All(char.IsAsciiLetterOrDigit))
        {
            return null;
        }

        var returned = await db.OnlinePayments.AsNoTracking()
            .Where(row => row.Authority == authority)
            .Select(row => new ReturnedPayment(row.Id, row.SessionCount == null))
            .SingleOrDefaultAsync(cancellationToken);
        if (returned is not null)
        {
            try
            {
                await settler.SettleAsync(returned.Id, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Someone who has just paid goes on to their purchase's page, never to an error: it
                // says the result is not known yet, and the job settles it.
                LogNotSettled(logger, exception, returned.Id);
            }
        }

        return returned;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Online payment {OnlinePaymentId} could not be settled as its member came back; the job tries again")]
    private static partial void LogNotSettled(ILogger logger, Exception exception, Guid onlinePaymentId);
}
