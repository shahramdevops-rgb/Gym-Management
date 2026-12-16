namespace Gym.Application.Bookings.SetSelfPick;

/// <summary>
/// «برنامه‌چینی شاگرد» (15.6d): the student may pick up to <paramref name="PerWeek"/> sessions a week
/// themselves; <c>null</c> takes the permission back.
/// </summary>
public sealed record SetSelfPickCommand(int? PerWeek);
