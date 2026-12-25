using System.Globalization;
using System.Net;
using System.Text.Json;

using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.OnlinePayments;
using Gym.Application.Common;

using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.SiteRecords;

/// <summary>
/// «کیف پول من» in the app (BUSINESS_RULES.md §18 <i>In the app</i>, task 18.5): the balance, when the app
/// speaks of a wallet at all, and its movements without the staff's names and words. Who may ask is
/// <see cref="SiteRecordsTests"/>'s, with every other record's.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class MyWalletTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    private const string WalletPath = "/api/site/me/wallet";
    private const string MovementsPath = $"{WalletPath}/movements?page=1&pageSize=10";
    private const string OtherPhone = "+989127654321";

    // ---- When it is shown ----

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 500_000, true)]
    [InlineData(false, 0, false)]
    [InlineData(false, 500_000, true)]
    public async Task Wallet_ByTheSwitchAndTheBalance_IsShownWhileItIsOnOrHoldsMoney(bool isEnabled, int balance, bool isShown)
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ConfigureAsync(Fixture);
        if (balance > 0)
        {
            await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, balance);
        }

        await TestWallets.ConfigureAsync(Fixture, isEnabled);

        var wallet = await GetOkAsync(client, token, WalletPath);

        wallet.GetProperty("isShown").GetBoolean().ShouldBe(isShown);
        wallet.GetProperty("canBeCharged").GetBoolean().ShouldBe(isEnabled);
        wallet.GetProperty("balance").GetDecimal().ShouldBe(balance);
    }

    [Fact]
    public async Task Wallet_OfASiteUser_IsNotShownThoughItIsOn()
    {
        // They have none (§16): the desk could not charge it if they came.
        await AddSiteUserAsync();
        await TestWallets.ConfigureAsync(Fixture);
        using var client = Fixture.CreateClient();

        var wallet = await GetOkAsync(client, await SignInAsync(client), WalletPath);

        wallet.GetProperty("isShown").GetBoolean().ShouldBeFalse();
        wallet.GetProperty("canBeCharged").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Wallet_AnotherMembersCharge_IsNotSeen()
    {
        var (_, client, token) = await BuyerAsync();
        var other = await AddMemberAsync(OtherPhone);
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ConfigureAsync(Fixture);
        await TestWallets.ChargeOkAsync(desk, deskToken, other.Id, 700_000m);

        (await GetOkAsync(client, token, WalletPath)).GetProperty("balance").GetDecimal().ShouldBe(0m);
        (await GetOkAsync(client, token, MovementsPath)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    // ---- The movements ----

    [Fact]
    public async Task Movements_EveryKind_AreListedNewestFirstWithWhatWasLeft()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ConfigureAsync(Fixture);
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, 2_000_000m, "Card");
        var today = Fixture.Services.GetRequiredService<IGymCalendar>().Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await PostOkAsync(client, token, $"{PurchasesPath}/from-wallet", new { sessionCount = 12, amount = 1_800_000m, startDate = today });
        var plan = (await PlansAsync()).ShouldHaveSingleItem();
        await PostOkAsync(desk, deskToken, $"/api/subscriptions/{plan.Id}/cancel", new { reason = "دلیل داخلی لغو" });
        await PostOkAsync(desk, deskToken, $"/api/members/{member.Id}/wallet/withdrawals",
            new { amount = 500_000m, method = "Cash", reason = "دلیل داخلی پس دادن", requestId = Guid.CreateVersion7() });

        var movements = await GetOkAsync(client, token, MovementsPath);

        movements.GetProperty("items").EnumerateArray()
            .Select(row => (row.GetProperty("kind").GetString(), row.GetProperty("amount").GetDecimal(), row.GetProperty("balanceAfter").GetDecimal()))
            .ShouldBe(
            [
                ("Withdrawal", 500_000m, 1_500_000m),
                ("Returned", 1_800_000m, 2_000_000m),
                ("Spent", 1_800_000m, 200_000m),
                ("Charge", 2_000_000m, 2_000_000m),
            ]);
        var spent = movements.GetProperty("items")[2];
        spent.GetProperty("targetKind").GetString().ShouldBe("Subscription");
        spent.GetProperty("subscriptionPlan").GetProperty("totalSessions").GetInt32().ShouldBe(12);
        movements.GetProperty("items")[3].GetProperty("method").GetString().ShouldBe("Card");

        // Who did it and what they wrote are the staff's (§15 The member's own records).
        var text = movements.GetRawText();
        text.ShouldNotContain("reason", Case.Insensitive);
        text.ShouldNotContain("receivedBy", Case.Insensitive);
        text.ShouldNotContain("داخلی");
    }

    [Fact]
    public async Task Movements_OnePerPage_KeepsWhatWasLeftOnEach()
    {
        var (member, client, token) = await BuyerAsync();
        var (desk, deskToken, _) = await DeskAsync();
        await TestWallets.ConfigureAsync(Fixture);
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, 100_000m);
        await TestWallets.ChargeOkAsync(desk, deskToken, member.Id, 50_000m);

        var older = await GetOkAsync(client, token, $"{WalletPath}/movements?page=2&pageSize=1");

        older.GetProperty("totalCount").GetInt32().ShouldBe(2);
        older.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("balanceAfter").GetDecimal().ShouldBe(100_000m);
    }

    [Fact]
    public async Task Movements_AWrongPage_IsRefused()
    {
        var (_, client, token) = await BuyerAsync();

        using var response = await SendAsync(client, token, HttpMethod.Get, $"{WalletPath}/movements?page=0&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task PostOkAsync(HttpClient client, string token, string path, object body)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path, body);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
    }
}
