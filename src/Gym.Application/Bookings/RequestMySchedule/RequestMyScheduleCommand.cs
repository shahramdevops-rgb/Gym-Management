using Gym.Application.Bookings.SetStudentSchedule;

namespace Gym.Application.Bookings.RequestMySchedule;

/// <summary>«ارسال برای مربی»: the weekly sessions the student picked themselves (15.6d).</summary>
public sealed record RequestMyScheduleCommand(IReadOnlyList<WeeklySlotItem> Slots);
