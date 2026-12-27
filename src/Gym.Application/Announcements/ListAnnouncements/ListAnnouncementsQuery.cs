using Gym.Application.Common.Paging;

namespace Gym.Application.Announcements.ListAnnouncements;

/// <summary>Bound from the query string: <c>GET /api/announcements?page=1&amp;pageSize=20</c>.</summary>
public sealed record ListAnnouncementsQuery(int Page = 1, int PageSize = PagingRules.DefaultPageSize);
