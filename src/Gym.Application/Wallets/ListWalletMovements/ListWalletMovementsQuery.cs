using Gym.Application.Common.Paging;

namespace Gym.Application.Wallets.ListWalletMovements;

/// <summary>Bound from the query string: <c>GET /api/members/{memberId}/wallet/movements?page=1&amp;pageSize=20</c>.</summary>
public sealed record ListWalletMovementsQuery(int Page = 1, int PageSize = PagingRules.DefaultPageSize);
