using FluentValidation;

using Gym.Application.Common.Paging;

namespace Gym.Application.Discounts.ListDiscountCodes;

public sealed class ListDiscountCodesValidator : AbstractValidator<ListDiscountCodesQuery>
{
    public ListDiscountCodesValidator()
    {
        RuleFor(query => query.Page).ValidPage();
        RuleFor(query => query.PageSize).ValidPageSize();
    }
}
