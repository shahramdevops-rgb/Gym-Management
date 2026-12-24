using System.Net;
using System.Text.Json;

using Gym.Api.Configuration;
using Gym.Api.IntegrationTests.Infrastructure;

namespace Gym.Api.IntegrationTests.Pricing;

/// <summary>
/// The price of a session on the gym's public page: <c>GET /api/site/prices</c> (BUSINESS_RULES.md
/// §17, task 17.1). Anyone reads it, and it says nothing more than the page shows.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class SitePricesEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string Path = "/api/site/prices";

    [Fact]
    public async Task Get_WithoutSigningIn_GivesTodaysSessionPriceAndNothingElse()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 120_000m, singleVisitPrice: 150_000m);
        using var client = Fixture.CreateClient();

        var answer = await GetAsync(client);

        // The single visit's price and the version belong to the panel.
        answer.EnumerateObject().Select(property => property.Name).ShouldBe(["sessionPrice"]);
        answer.GetProperty("sessionPrice").GetDecimal().ShouldBe(120_000m);
    }

    [Fact]
    public async Task Get_AfterTheOwnerChangesThePrice_GivesTheNewOne()
    {
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 120_000m, singleVisitPrice: 150_000m);
        using var client = Fixture.CreateClient();
        await GetAsync(client);

        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 135_000m, singleVisitPrice: 150_000m);

        (await GetAsync(client)).GetProperty("sessionPrice").GetDecimal().ShouldBe(135_000m);
    }

    [Fact]
    public async Task Get_BeforeTheOwnerSetsAPrice_GivesNone()
    {
        using var client = Fixture.CreateClient();

        (await GetAsync(client)).GetProperty("sessionPrice").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Get_MoreThanTheLimitFromOneAddress_IsTurnedAway()
    {
        using var client = Fixture.CreateClient(new Dictionary<string, string?>
        {
            [$"{SitePricesRateLimitOptions.SectionName}:PermitLimit"] = "2",
        });
        await GetAsync(client);
        await GetAsync(client);

        using var third = await client.GetAsync(Path, TestContext.Current.CancellationToken);

        third.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Path, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var body = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        using var document = await JsonDocument.ParseAsync(body, cancellationToken: TestContext.Current.CancellationToken);
        return document.RootElement.Clone();
    }
}
