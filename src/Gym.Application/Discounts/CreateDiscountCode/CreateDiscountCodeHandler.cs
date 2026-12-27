using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Discounts.CreateDiscountCode;

/// <summary>The Owner makes a discount code (BUSINESS_RULES.md §3 <i>Discount codes</i>).</summary>
public sealed class CreateDiscountCodeHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<DiscountCodeResponse>> Handle(CreateDiscountCodeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var today = calendar.Today();
        var created = DiscountCode.Create(
            command.Code, command.Kind, command.Value, command.LastDay, command.MaxUses, command.MemberId, today);
        if (created.IsFailure)
        {
            return Result.Failure<DiscountCodeResponse>(created.Error);
        }

        if (command.MemberId is { } memberId && !await db.Members.AnyAsync(member => member.Id == memberId, cancellationToken))
        {
            return Result.Failure<DiscountCodeResponse>(MemberErrors.NotFound);
        }

        var code = created.Value;
        db.DiscountCodes.Add(code);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException exception) when (exception.ConstraintName == DiscountConstraints.UniqueCode)
        {
            return Result.Failure<DiscountCodeResponse>(DiscountErrors.CodeAlreadyExists);
        }

        return (await DiscountCodeReader.ReadAsync(
            db, db.DiscountCodes.AsNoTracking().Where(row => row.Id == code.Id), today, cancellationToken)).Single();
    }
}
