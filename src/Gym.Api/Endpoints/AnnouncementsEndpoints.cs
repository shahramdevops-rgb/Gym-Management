using System.Security.Claims;

using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Filters;
using Gym.Application.Announcements;
using Gym.Application.Announcements.CreateAnnouncement;
using Gym.Application.Announcements.GetMyAnnouncements;
using Gym.Application.Announcements.ListAnnouncements;
using Gym.Application.Announcements.SeeMyAnnouncements;
using Gym.Application.Announcements.TakeBackAnnouncement;
using Gym.Application.Common.Paging;

namespace Gym.Api.Endpoints;

/// <summary>
/// Announcements (اعلان‌ها, BUSINESS_RULES.md §19): the Owner writes them and takes them back, and a member
/// reads in the app those that are for them.
/// </summary>
public static class AnnouncementsEndpoints
{
    private const string Prefix = "/api/announcements";

    public static IEndpointRouteBuilder MapAnnouncementsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var announcements = app.MapGroup(Prefix)
            .WithTags("Announcements")
            .RequireAuthorization(Policies.OwnerOnly)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        announcements.MapGet("/", async ([AsParameters] ListAnnouncementsQuery query, ListAnnouncementsHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<ListAnnouncementsQuery>>()
            .WithName("ListAnnouncements")
            .Produces<PagedResponse<AnnouncementResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        announcements.MapPost("/", async (CreateAnnouncementCommand command, CreateAnnouncementHandler handler, CancellationToken ct) =>
                (await handler.Handle(command, ct)).ToHttpResult(announcement => Results.Created($"{Prefix}/{announcement.Id}", announcement)))
            .AddEndpointFilter<ValidationFilter<CreateAnnouncementCommand>>()
            .WithName("CreateAnnouncement")
            .Produces<AnnouncementResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        announcements.MapPost("/{id:guid}/take-back", async (Guid id, TakeBackAnnouncementHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, ct)).ToHttpResult())
            .WithName("TakeBackAnnouncement")
            .Produces<AnnouncementResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var mine = app.MapGroup($"{SitePaths.Root}/me/announcements")
            .WithTags("Announcements")
            .RequireAuthorization(Policies.SiteMember)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mine.MapGet("/", async (ClaimsPrincipal user, GetMyAnnouncementsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetMyAnnouncements")
            .Produces<MyAnnouncementsResponse>();

        mine.MapPost("/seen", async (ClaimsPrincipal user, SeeMyAnnouncementsCommand command, SeeMyAnnouncementsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("SeeMyAnnouncements")
            .Produces<MyAnnouncementsResponse>();

        return app;
    }
}
