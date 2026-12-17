namespace Gym.Application.Common.Sms;

/// <summary>
/// Hands the SMS of a month's first student to the background job runner (BUSINESS_RULES.md §15
/// <i>The month's top students</i>, task 15.7t), so the night's announcement never waits for the
/// provider.
/// </summary>
/// <remarks>The same as <see cref="IScheduleRequestSmsScheduler"/>: the job decides again when it runs.</remarks>
public interface ITopStudentSmsScheduler
{
    /// <summary>The SMS for this place (a <c>MonthlyTopStudent</c> row) is sent as soon as a worker is free.</summary>
    void SendNow(Guid topStudentId);

    /// <summary>The SMS for this place is sent at this moment (UTC), not before.</summary>
    void SendAt(Guid topStudentId, DateTimeOffset at);
}
