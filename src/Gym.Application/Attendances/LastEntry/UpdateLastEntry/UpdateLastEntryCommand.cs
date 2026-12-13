using Gym.Domain.Attendances;

namespace Gym.Application.Attendances.LastEntry.UpdateLastEntry;

/// <summary>All seven days at once, as the settings form sends them; <c>null</c> turns a day off.</summary>
/// <param name="Version">The <c>version</c> from the times as they were read before editing.</param>
public sealed record UpdateLastEntryCommand(
    TimeOnly? Saturday,
    TimeOnly? Sunday,
    TimeOnly? Monday,
    TimeOnly? Tuesday,
    TimeOnly? Wednesday,
    TimeOnly? Thursday,
    TimeOnly? Friday,
    uint Version)
{
    public LastEntryTimes ToTimes() => new(Saturday, Sunday, Monday, Tuesday, Wednesday, Thursday, Friday);
}
