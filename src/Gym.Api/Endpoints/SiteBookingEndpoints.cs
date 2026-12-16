using System.Security.Claims;

using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Filters;
using Gym.Application.Bookings;
using Gym.Application.Bookings.AcceptScheduleRequest;
using Gym.Application.Bookings.AnswerLeaveRequest;
using Gym.Application.Bookings.CancelMyLeave;
using Gym.Application.Bookings.CancelMyScheduleRequest;
using Gym.Application.Bookings.CheckStudentSchedule;
using Gym.Application.Bookings.DeclineScheduleRequest;
using Gym.Application.Bookings.EndStudentSchedule;
using Gym.Application.Bookings.GetLeaveRequests;
using Gym.Application.Bookings.GetMyAttendance;
using Gym.Application.Bookings.GetMyCancellations;
using Gym.Application.Bookings.GetMySessions;
using Gym.Application.Bookings.GetSessionStudents;
using Gym.Application.Bookings.GetStudentAttendance;
using Gym.Application.Bookings.GetStudentSchedule;
using Gym.Application.Bookings.GetTrainerDay;
using Gym.Application.Bookings.LeaveMySession;
using Gym.Application.Bookings.MoveMySession;
using Gym.Application.Bookings.RemoveSessionStudent;
using Gym.Application.Bookings.RequestMySchedule;
using Gym.Application.Bookings.ReturnToMySession;
using Gym.Application.Bookings.SeeMyCancellations;
using Gym.Application.Bookings.SetSelfPick;
using Gym.Application.Bookings.SetStudentSchedule;
using Gym.Application.Coaching;

namespace Gym.Api.Endpoints;

/// <summary>
/// Students in the trainer's sessions on the site (BUSINESS_RULES.md §15 <i>Students in sessions</i>,
/// task 15.6b): the trainer's «برنامهٔ ثابت» of each student and «شاگردان سانس» behind
/// <see cref="Policies.SiteTrainer"/>, the member's «سانس‌های من» behind <see cref="Policies.SiteMember"/>.
/// No path names the trainer: it is always the signed-in account. The handlers read the roles again
/// from the database, since a token's may be 15 minutes old.
/// </summary>
public static class SiteBookingEndpoints
{
    public static IEndpointRouteBuilder MapSiteBookingEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var schedule = app.MapGroup($"{SitePaths.Root}/coaching/students/{{memberId:guid}}/schedule")
            .WithTags("Site bookings")
            .RequireAuthorization(Policies.SiteTrainer)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        schedule.MapGet("/", async (Guid memberId, ClaimsPrincipal user, GetStudentScheduleHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, ct)).ToHttpResult())
            .WithName("GetStudentSchedule")
            .Produces<StudentScheduleResponse>();

        schedule.MapPut("/", async (Guid memberId, ClaimsPrincipal user, SetStudentScheduleCommand command, SetStudentScheduleHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<SetStudentScheduleCommand>>()
            .WithName("SetStudentSchedule")
            .Produces<StudentScheduleResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // A read that takes a body: what the save would do, with nothing kept.
        schedule.MapPost("/check", async (Guid memberId, ClaimsPrincipal user, SetStudentScheduleCommand command, CheckStudentScheduleHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<SetStudentScheduleCommand>>()
            .WithName("CheckStudentSchedule")
            .Produces<ScheduleCheckResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        schedule.MapDelete("/", async (Guid memberId, ClaimsPrincipal user, EndStudentScheduleHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, ct)).ToHttpResult())
            .WithName("EndStudentSchedule")
            .Produces<StudentScheduleResponse>();

        // «برنامه‌چینی شاگرد» (15.6d): the student may pick up to this many sessions a week; null takes it back.
        schedule.MapPut("/self-pick", async (Guid memberId, ClaimsPrincipal user, SetSelfPickCommand command, SetSelfPickHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, command, ct)).ToHttpResult())
            .WithName("SetSelfPick")
            .Produces<StudentScheduleResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        var roster = app.MapGroup($"{SitePaths.Root}/timetable/days/{{date}}/students")
            .WithTags("Site bookings")
            .RequireAuthorization(Policies.SiteTrainer)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        roster.MapGet("/", async (DateOnly date, ClaimsPrincipal user, GetSessionStudentsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), date, ct)).ToHttpResult())
            .WithName("GetSessionStudents")
            .Produces<SessionStudentsResponse>();

        roster.MapPost("/remove", async (DateOnly date, ClaimsPrincipal user, RemoveSessionStudentCommand command, RemoveSessionStudentHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), date, command, ct)).ToHttpResult())
            .WithName("RemoveSessionStudent")
            .Produces<SessionStudentsResponse>();

        // Attendance from the desk's check-ins (BUSINESS_RULES.md §15 Attendance for the trainer, 15.7).
        var attendance = app.MapGroup($"{SitePaths.Root}/coaching")
            .WithTags("Site bookings")
            .RequireAuthorization(Policies.SiteTrainer)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // Today's, as 15.7 had it (the home's cards; an app still on the old page keeps working).
        attendance.MapGet("/today", async (ClaimsPrincipal user, GetTrainerDayHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), date: null, ct)).ToHttpResult())
            .WithName("GetTrainerToday")
            .Produces<TrainerDayResponse>();

        // Any day up to today (15.7d).
        attendance.MapGet("/days/{date}", async (DateOnly date, ClaimsPrincipal user, GetTrainerDayHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), date, ct)).ToHttpResult())
            .WithName("GetTrainerDay")
            .Produces<TrainerDayResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        attendance.MapGet("/students/{memberId:guid}/attendance", async (Guid memberId, DateOnly from, DateOnly to, ClaimsPrincipal user, GetStudentAttendanceHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), memberId, from, to, ct)).ToHttpResult())
            .WithName("GetStudentAttendance")
            .Produces<StudentAttendanceResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // «درخواست‌های مرخصی» on the trainer's home (BUSINESS_RULES.md §15 Leave by request, 15.7i).
        attendance.MapGet("/leave-requests", async (ClaimsPrincipal user, GetLeaveRequestsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetLeaveRequests")
            .Produces<LeaveRequestsResponse>();

        attendance.MapPost("/leave-requests/{id:guid}/accept", async (Guid id, ClaimsPrincipal user, AnswerLeaveRequestHandler handler, CancellationToken ct) =>
                (await handler.AcceptAsync(SiteUser.AccountId(user), id, ct)).ToHttpResult())
            .WithName("AcceptLeaveRequest")
            .Produces<LeaveRequestsResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        attendance.MapPost("/leave-requests/{id:guid}/decline", async (Guid id, ClaimsPrincipal user, AnswerLeaveRequestHandler handler, CancellationToken ct) =>
                (await handler.DeclineAsync(SiteUser.AccountId(user), id, ct)).ToHttpResult())
            .WithName("DeclineLeaveRequest")
            .Produces<LeaveRequestsResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        // A program a student picked (15.6d), in «درخواست‌ها»: «تأیید» saves it as the trainer's own
        // save would, or names the dates that filled meanwhile and keeps nothing; «رد» asks nothing.
        attendance.MapPost("/schedule-requests/{id:guid}/accept", async (Guid id, ClaimsPrincipal user, AcceptScheduleRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), id, ct)).ToHttpResult())
            .WithName("AcceptScheduleRequest")
            .Produces<ScheduleCheckResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        attendance.MapPost("/schedule-requests/{id:guid}/decline", async (Guid id, ClaimsPrincipal user, DeclineScheduleRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), id, ct)).ToHttpResult())
            .WithName("DeclineScheduleRequest")
            .Produces<StudentsResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        var mine = app.MapGroup($"{SitePaths.Root}/me/sessions")
            .WithTags("Site bookings")
            .RequireAuthorization(Policies.SiteMember)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mine.MapGet("/", async (ClaimsPrincipal user, GetMySessionsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetMySessions")
            .Produces<MySessionsResponse>();

        mine.MapPost("/leave", async (ClaimsPrincipal user, LeaveMySessionCommand command, LeaveMySessionHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("LeaveMySession")
            .Produces<MySessionsResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // «لغو درخواست»: a leave request the trainer has not answered (15.7i).
        mine.MapPost("/leave/cancel", async (ClaimsPrincipal user, CancelMyLeaveCommand command, CancelMyLeaveHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("CancelMyLeave")
            .Produces<MySessionsResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        mine.MapPost("/return", async (ClaimsPrincipal user, ReturnToMySessionCommand command, ReturnToMySessionHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("ReturnToMySession")
            .Produces<MySessionsResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        mine.MapPost("/move", async (ClaimsPrincipal user, MoveMySessionCommand command, MoveMySessionHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("MoveMySession")
            .Produces<MySessionsResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // «برنامه‌ات را بچین» (15.6d): the weekly sessions the student picked, for the trainer to confirm.
        mine.MapPost("/schedule-request", async (ClaimsPrincipal user, RequestMyScheduleCommand command, RequestMyScheduleHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<RequestMyScheduleCommand>>()
            .WithName("RequestMySchedule")
            .Produces<MySessionsResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        mine.MapPost("/schedule-request/cancel", async (ClaimsPrincipal user, CancelMyScheduleRequestHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("CancelMyScheduleRequest")
            .Produces<MySessionsResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        // «حضور من» (BUSINESS_RULES.md §15 The member's own attendance, 15.7j): read only.
        app.MapGet($"{SitePaths.Root}/me/attendance", async (DateOnly from, DateOnly to, ClaimsPrincipal user, GetMyAttendanceHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), from, to, ct)).ToHttpResult())
            .WithTags("Site bookings")
            .RequireAuthorization(Policies.SiteMember)
            .WithName("GetMyAttendance")
            .Produces<MyAttendanceResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        // «سانس لغو شد» on the home (task 15.6c): the sessions the trainer cancelled, and «دیدم».
        mine.MapGet("/cancelled", async (ClaimsPrincipal user, GetMyCancellationsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetMyCancellations")
            .Produces<MyCancellationsResponse>();

        mine.MapPost("/cancelled/seen", async (ClaimsPrincipal user, SeeMyCancellationsCommand command, SeeMyCancellationsHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithName("SeeMyCancellations")
            .Produces<MyCancellationsResponse>();

        return app;
    }
}
