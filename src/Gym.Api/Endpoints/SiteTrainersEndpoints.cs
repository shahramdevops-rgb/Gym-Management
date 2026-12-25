using Gym.Api.Authorization;
using Gym.Api.Configuration;
using Gym.Application.Coaching.GetPublicTrainers;

namespace Gym.Api.Endpoints;

/// <summary>
/// The trainers' cards on the gym's public page (roadmap 14.1, BUSINESS_RULES.md §15 <i>A trainer's
/// card</i>), for anyone, without signing in.
/// </summary>
/// <remarks>
/// As <see cref="SitePricesEndpoints"/>: the gym's public address hands exactly this path to the API
/// (deploy/Caddyfile), and it is read-only with a limit per address. The photos have their own
/// address, the app's (<see cref="SiteCoachingEndpoints"/>).
/// </remarks>
public static class SiteTrainersEndpoints
{
    public static IEndpointRouteBuilder MapSiteTrainersEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet($"{SitePaths.Root}/trainers", async (GetPublicTrainersHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(ct)))
            .WithTags("Site trainers")
            .RequireRateLimiting(RateLimitingConfiguration.SiteTrainersPolicy)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .WithName("ListPublicTrainers")
            .Produces<IReadOnlyList<PublicTrainerResponse>>();

        return app;
    }
}
