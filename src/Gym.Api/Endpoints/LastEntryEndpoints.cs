using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Filters;
using Gym.Application.Attendances.LastEntry;
using Gym.Application.Attendances.LastEntry.GetLastEntry;
using Gym.Application.Attendances.LastEntry.UpdateLastEntry;

namespace Gym.Api.Endpoints;

/// <summary>
/// The last entry of each day (BUSINESS_RULES.md §7 <i>Last entry</i>, roadmap 6.5.40). Setting the
/// times is the Owner's job; the desk's map says when today's has passed, so both roles read them.
/// </summary>
/// <remarks>
/// Each endpoint names its own policy rather than inheriting one from the group, so a new endpoint
/// here cannot quietly get the wrong one (the lesson of task 6.5.1).
/// </remarks>
public static class LastEntryEndpoints
{
    public static IEndpointRouteBuilder MapLastEntryEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var lastEntry = app.MapGroup("/api/last-entry")
            .WithTags("LastEntry")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        lastEntry.MapGet("/", async (GetLastEntryHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(ct)))
            .RequireAuthorization(Policies.StaffOrOwner)
            .WithName("GetLastEntry")
            .Produces<LastEntryResponse>();

        lastEntry.MapPut("/", async (UpdateLastEntryCommand command, UpdateLastEntryHandler handler, CancellationToken ct) =>
                (await handler.Handle(command, ct)).ToHttpResult())
            .RequireAuthorization(Policies.OwnerOnly)
            .AddEndpointFilter<ValidationFilter<UpdateLastEntryCommand>>()
            .WithName("UpdateLastEntry")
            .Produces<LastEntryResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
