using Gym.Domain.Bookings;

namespace Gym.Application.Bookings.CheckStudentSchedule;

/// <param name="Sessions">The dates the schedule puts the student in a session.</param>
/// <param name="Full">Those with no room; the schedule cannot be saved while there is one.</param>
public sealed record ScheduleCheckResponse(int Sessions, IReadOnlyList<FullSessionResponse> Full)
{
    internal static ScheduleCheckResponse From(ScheduleFit fit) =>
        new(
            fit.Held.Count,
            fit.Full.Select(session => new FullSessionResponse(session.Date, session.Start, session.End, session.Waiting)).ToList());
}

/// <param name="Waiting">
/// How many of its places are only held by other students' picks (15.6g): the trainer frees or fills
/// them by answering those in «درخواست‌ها».
/// </param>
public sealed record FullSessionResponse(DateOnly Date, TimeOnly Start, TimeOnly End, int Waiting);
