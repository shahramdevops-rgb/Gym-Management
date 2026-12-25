using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Application.Wallets;
using Gym.Application.Wallets.GetMemberWallet;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The members' wallets as a precondition for testing something else (BUSINESS_RULES.md §18): the
/// Owner's switch and limits, a charge at the desk, and what is on a wallet now.
/// </summary>
internal static class TestWallets
{
    /// <summary>
    /// Writes the switch and the limits straight to the one row, the way the Owner's screen would
    /// leave them. The defaults let any amount these tests use through.
    /// </summary>
    internal static async Task ConfigureAsync(
        DatabaseFixture fixture, bool isEnabled = true, decimal minCharge = 1_000m, decimal maxCharge = 50_000_000m,
        decimal maxBalance = 50_000_000m, bool isOnlineEnabled = false)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE wallet_settings
            SET is_enabled = {isEnabled}, is_online_enabled = {isOnlineEnabled}, min_charge = {minCharge}, max_charge = {maxCharge}, max_balance = {maxBalance}
            """,
            TestContext.Current.CancellationToken);
    }

    internal static Task<HttpResponseMessage> ChargeAsync(
        HttpClient client, string token, Guid memberId, decimal amount, string method = "Cash", string? reference = null,
        Guid? requestId = null) =>
            SendAsync(client, token, HttpMethod.Post, $"/api/members/{memberId}/wallet/charges",
                new { amount, method, referenceNumber = reference, requestId = requestId ?? Guid.CreateVersion7() });

    internal static async Task<WalletChangeResponse> ChargeOkAsync(
        HttpClient client, string token, Guid memberId, decimal amount, string method = "Cash")
    {
        using var response = await ChargeAsync(client, token, memberId, amount, method);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<WalletChangeResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    internal static async Task<decimal> BalanceAsync(HttpClient client, string token, Guid memberId)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, $"/api/members/{memberId}/wallet", body: null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<MemberWalletResponse>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Balance;
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string token, HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }
}
