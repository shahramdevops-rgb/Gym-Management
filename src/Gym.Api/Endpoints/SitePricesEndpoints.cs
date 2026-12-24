using Gym.Api.Authorization;
using Gym.Api.Configuration;
using Gym.Application.Pricing.GetSitePrices;

namespace Gym.Api.Endpoints;

/// <summary>
/// The price of a session on the gym's public page (roadmap 17.1, BUSINESS_RULES.md §17), for
/// anyone, without signing in.
/// </summary>
/// <remarks>
/// The gym's public address hands exactly this path to the API (deploy/Caddyfile), as it does the
/// shop's. Anonymous and read-only, so it carries a per-address limit: without one anyone could
/// send requests as fast as the network allows, and each one reaches the database.
/// </remarks>
public static class SitePricesEndpoints
{
    public static IEndpointRouteBuilder MapSitePricesEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet($"{SitePaths.Root}/prices", async (GetSitePricesHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(ct)))
            .WithTags("Site prices")
            .RequireRateLimiting(RateLimitingConfiguration.SitePricesPolicy)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .WithName("GetSitePrices")
            .Produces<SitePricesResponse>();

        return app;
    }
}
