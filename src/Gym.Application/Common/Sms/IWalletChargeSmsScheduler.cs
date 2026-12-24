namespace Gym.Application.Common.Sms;

/// <summary>
/// Hands the SMS about a charge of a member's wallet to the background job runner (BUSINESS_RULES.md
/// §18 <i>The SMS for a charge</i>, task 18.3), so the desk never waits for the provider.
/// </summary>
/// <remarks>
/// The job runner (Hangfire, in Gym.Infrastructure/Jobs) keeps what it was given in the database, so
/// a message waiting for 10:00 outlives a restart. The job decides again, when it runs, whether it is
/// still to be sent.
/// </remarks>
public interface IWalletChargeSmsScheduler
{
    /// <param name="paymentId">The charge: the row it wrote in <c>payments</c>.</param>
    void SendNow(Guid paymentId);

    /// <summary>The SMS is sent at this moment (UTC), not before.</summary>
    void SendAt(Guid paymentId, DateTimeOffset at);
}
