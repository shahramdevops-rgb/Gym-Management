using FluentValidation;

using Gym.Application.Common.Paging;

namespace Gym.Application.Wallets.ListWalletMovements;

public sealed class ListWalletMovementsValidator : AbstractValidator<ListWalletMovementsQuery>
{
    public ListWalletMovementsValidator()
    {
        RuleFor(query => query.Page).ValidPage();
        RuleFor(query => query.PageSize).ValidPageSize();
    }
}
