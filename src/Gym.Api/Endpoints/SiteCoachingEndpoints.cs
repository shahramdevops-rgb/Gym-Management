using System.Security.Claims;

using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Configuration;
using Gym.Api.Filters;
using Gym.Application.Bookings;
using Gym.Application.Coaching;
using Gym.Application.Coaching.AcceptRenewalRequest;
using Gym.Application.Coaching.AcceptTrainerRequest;
using Gym.Application.Coaching.BringStudentBack;
using Gym.Application.Coaching.CancelRenewalRequest;
using Gym.Application.Coaching.CancelTrainerRequest;
using Gym.Application.Coaching.DeclineRenewalRequest;
using Gym.Application.Coaching.DeclineTrainerRequest;
using Gym.Application.Coaching.EndMyTrainer;
using Gym.Application.Coaching.EndStudent;
using Gym.Application.Coaching.GetMyCoachingNews;
using Gym.Application.Coaching.GetMyTopPlaces;
using Gym.Application.Coaching.GetMyTrainer;
using Gym.Application.Coaching.GetStudentNews;
using Gym.Application.Coaching.GetStudents;
using Gym.Application.Coaching.GetTopStudents;
using Gym.Application.Coaching.GetTrainerCard;
using Gym.Application.Coaching.ListTrainerChoices;
using Gym.Application.Coaching.MoveStudentToPast;
using Gym.Application.Coaching.RenewCoachingPeriod;
using Gym.Application.Coaching.RequestRenewal;
using Gym.Application.Coaching.RequestTrainer;
using Gym.Application.Coaching.SetCoachingDaysLeft;
using Gym.Application.Coaching.SeeMyCoachingNews;
using Gym.Application.Coaching.SeeMyTopPlaces;
using Gym.Application.Coaching.SeeStudentNews;
using Gym.Application.Trainers.GetTrainerPhoto;

namespace Gym.Api.Endpoints;

/// <summary>
/// A member and their trainer on the site (BUSINESS_RULES.md §15 <i>A member and their trainer</i>):
/// the member's «مربی من» behind <see cref="Policies.SiteMember"/>, the trainer's requests and
/// «شاگردان من» behind <see cref="Policies.SiteTrainer"/>. The handlers read the roles again from the
/// database, since a token's may be 15 minutes old.
/// </summary>
public static class SiteCoachingEndpoints
{
    public static IEndpointRouteBuilder MapSiteCoachingEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var root = $"{SitePaths.Root}/coaching";

        var member = app.MapGroup(root)
            .WithTags("Site coaching")
            .RequireAuthorization(Policies.SiteMember)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        member.MapGet("/trainers", async (ClaimsPrincipal user, ListTrainerChoicesHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("ListSiteTrainers")
            .Produces<IReadOnlyList<TrainerChoiceResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        member.MapGet("/trainers/{trainerId:guid}", async (ClaimsPrincipal user, Guid trainerId, GetTrainerCardHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), trainerId, ct)).ToHttpResult())
            .WithName("GetSiteTrainerCard")
            .Produces<TrainerCardResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // Outside the member's group: an <img> sends no token (GetTrainerPhotoHandler). A stranger can
        // ask too, so it shares the public photos' limit per address, as the shop's showcase does.
        app.MapGet($"{root}/trainers/photos/{{photoId:guid}}/{{size}}", async (
                Guid photoId, string size, GetTrainerPhotoHandler handler, HttpResponse response, CancellationToken ct) =>
                (await handler.HandleForSite(photoId, size, ct)).ToHttpResult(stream => PhotoFiles.Webp(stream, response)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfiguration.SiteShopPolicy)
            .WithTags("Site coaching")
            .WithName("GetSiteTrainerPhoto")
            .Produces(StatusCodes.Status200OK, contentType: "image/webp")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        member.MapGet("/my-trainer", async (ClaimsPrincipal user, GetMyTrainerHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetMyTrainer")
            .Produces<MyTrainerResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        member.MapPost("/my-trainer/request", async (ClaimsPrincipal user, RequestTrainerCommand command, RequestTrainerHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<RequestTrainerCommand>>()
            .WithName("RequestTrainer")
            .Produces<MyTrainerResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        member.MapPost("/my-trainer/cancel-request", async (ClaimsPrincipal user, CancelTrainerRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("CancelTrainerRequest")
            .Produces<MyTrainerResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        member.MapPost("/my-trainer/end", async (ClaimsPrincipal user, EndMyTrainerHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("EndMyTrainer")
            .Produces<MyTrainerResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // «درخواست تمدید» (15.7o): asked from the period's last days, taken back with «لغو درخواست».
        member.MapPost("/my-trainer/renewal-request", async (ClaimsPrincipal user, RequestRenewalHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("RequestRenewal")
            .Produces<MyTrainerResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        member.MapPost("/my-trainer/renewal-request/cancel", async (ClaimsPrincipal user, CancelRenewalRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("CancelRenewalRequest")
            .Produces<MyTrainerResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        member.MapGet("/my-trainer/news", async (ClaimsPrincipal user, GetMyCoachingNewsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetMyCoachingNews")
            .Produces<CoachingNewsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        member.MapPost("/my-trainer/news/seen", async (ClaimsPrincipal user, SeeCoachingNewsCommand command, SeeMyCoachingNewsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("SeeMyCoachingNews")
            .Produces<CoachingNewsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        // «شاگرد برتر ماه» (15.7t): the months the member was among a trainer's top three, until «دیدم».
        member.MapGet("/my-top-places", async (ClaimsPrincipal user, GetMyTopPlacesHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetMyTopPlaces")
            .Produces<MyTopPlacesResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        member.MapPost("/my-top-places/seen", async (ClaimsPrincipal user, SeeCoachingNewsCommand command, SeeMyTopPlacesHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("SeeMyTopPlaces")
            .Produces<MyTopPlacesResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var trainer = app.MapGroup(root)
            .WithTags("Site coaching")
            .RequireAuthorization(Policies.SiteTrainer)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        trainer.MapGet("/students", async (ClaimsPrincipal user, GetStudentsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetStudents")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        // The body is optional: an app still on the page before 15.7h sends none, and gets the 30 days.
        trainer.MapPost("/requests/{id:guid}/accept", async (
                Guid id, ClaimsPrincipal user, AcceptTrainerRequestCommand? command, AcceptTrainerRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), id, command, ct)).ToHttpResult())
            .WithName("AcceptTrainerRequest")
            .Produces<StudentsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        trainer.MapPost("/requests/{id:guid}/decline", async (Guid id, ClaimsPrincipal user, DeclineTrainerRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), id, ct)).ToHttpResult())
            .WithName("DeclineTrainerRequest")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // A student's «درخواست تمدید» (15.7o): «تمدید» with the days typed, or «رد کردن».
        trainer.MapPost("/renewal-requests/{id:guid}/accept", async (
                Guid id, ClaimsPrincipal user, AcceptRenewalRequestCommand command, AcceptRenewalRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), id, command, ct)).ToHttpResult())
            .WithName("AcceptRenewalRequest")
            .Produces<StudentsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        trainer.MapPost("/renewal-requests/{id:guid}/decline", async (Guid id, ClaimsPrincipal user, DeclineRenewalRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), id, ct)).ToHttpResult())
            .WithName("DeclineRenewalRequest")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        trainer.MapPost("/students/{memberId:guid}/end", async (Guid memberId, ClaimsPrincipal user, EndStudentHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, ct)).ToHttpResult())
            .WithName("EndStudent")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        trainer.MapPost("/students/{memberId:guid}/period", async (
                Guid memberId, ClaimsPrincipal user, RenewCoachingPeriodCommand command, RenewCoachingPeriodHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, command, ct)).ToHttpResult())
            .WithName("RenewCoachingPeriod")
            .Produces<StudentScheduleResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // «ویرایش دوره» (15.7k): the days left of a running period, earlier or later.
        trainer.MapPost("/students/{memberId:guid}/period/days-left", async (
                Guid memberId, ClaimsPrincipal user, SetCoachingDaysLeftCommand command, SetCoachingDaysLeftHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, command, ct)).ToHttpResult())
            .WithName("SetCoachingDaysLeft")
            .Produces<StudentScheduleResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // «شاگردان قبلی» (15.7s): an inactive student moved there («به قبلی‌ها»), or taken back («بازگرداندن»).
        trainer.MapPost("/students/{memberId:guid}/past", async (Guid memberId, ClaimsPrincipal user, MoveStudentToPastHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, ct)).ToHttpResult())
            .WithName("MoveStudentToPast")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        trainer.MapDelete("/students/{memberId:guid}/past", async (Guid memberId, ClaimsPrincipal user, BringStudentBackHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, ct)).ToHttpResult())
            .WithName("BringStudentBack")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // «برترهای ماه» (15.7t): the trainer's top three of a Jalali month up to this one.
        trainer.MapGet("/top-students", async (int year, int month, ClaimsPrincipal user, GetTopStudentsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), year, month, ct)).ToHttpResult())
            .WithName("GetTopStudents")
            .Produces<TopStudentsResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        trainer.MapGet("/students/news", async (ClaimsPrincipal user, GetStudentNewsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetStudentNews")
            .Produces<CoachingNewsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        trainer.MapPost("/students/news/seen", async (ClaimsPrincipal user, SeeCoachingNewsCommand command, SeeStudentNewsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("SeeStudentNews")
            .Produces<CoachingNewsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
