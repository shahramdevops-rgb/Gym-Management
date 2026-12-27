using FluentValidation;

using Gym.Application.Common.Paging;

namespace Gym.Application.Announcements.ListAnnouncements;

public sealed class ListAnnouncementsValidator : AbstractValidator<ListAnnouncementsQuery>
{
    public ListAnnouncementsValidator()
    {
        RuleFor(query => query.Page).ValidPage();
        RuleFor(query => query.PageSize).ValidPageSize();
    }
}
