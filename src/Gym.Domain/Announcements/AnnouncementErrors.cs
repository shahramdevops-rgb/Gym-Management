using Gym.Domain.Common;

namespace Gym.Domain.Announcements;

public static class AnnouncementErrors
{
    public static readonly Error TitleRequired = Error.Validation(
        "Announcements.TitleRequired",
        "An announcement needs a title.");

    public static readonly Error TitleTooLong = Error.Validation(
        "Announcements.TitleTooLong",
        $"An announcement's title is at most {Announcement.TitleMaxLength} characters.");

    public static readonly Error TextRequired = Error.Validation(
        "Announcements.TextRequired",
        "An announcement needs a text.");

    public static readonly Error TextTooLong = Error.Validation(
        "Announcements.TextTooLong",
        $"An announcement's text is at most {Announcement.TextMaxLength} characters.");

    public static readonly Error AudienceInvalid = Error.Validation(
        "Announcements.AudienceInvalid",
        "An announcement is for every active member, for those whose plan ended, or for one member.");

    public static readonly Error EndedWithinDaysInvalid = Error.Validation(
        "Announcements.EndedWithinDaysInvalid",
        $"The days since a plan ended are {Announcement.MinEndedWithinDays} to {Announcement.MaxEndedWithinDays}.");

    public static readonly Error MemberRequired = Error.Validation(
        "Announcements.MemberRequired",
        "An announcement for one member needs that member.");

    public static readonly Error LastDayInPast = Error.Validation(
        "Announcements.LastDayInPast",
        "An announcement's last day cannot be before today.");

    public static readonly Error LastDayAfterCode = Error.Validation(
        "Announcements.LastDayAfterCode",
        "An announcement cannot be shown after the last day of its discount code.");

    public static readonly Error CodeIsOneMembers = Error.Validation(
        "Announcements.CodeIsOneMembers",
        "This discount code is for one member, so its announcement is for that member only.");

    public static readonly Error NotFound = Error.NotFound(
        "Announcements.NotFound",
        "No such announcement.");
}
