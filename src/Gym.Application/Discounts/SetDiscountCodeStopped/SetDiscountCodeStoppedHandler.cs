using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Discounts;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Discounts.SetDiscountCodeStopped;

/// <summary>
/// The Owner stops a discount code, or lets it be used again (BUSINESS_RULES.md §3 <i>Discount codes</i>).
/// </summary>
/// <remarks>
/// Asked twice it changes nothing the second time, so no version is asked for: two Owners pressing «توقف»
/// at once want the same thing. The row is not locked before it is read: a sale already under way with the
/// code still counts.
/// </remarks>
public sealed class SetDiscountCodeStoppedHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time)
{
    public async Task<Result<DiscountCodeResponse>> Handle(Guid id, bool stopped, CancellationToken cancellationToken)
    {
        bool found;
        try
        {
            found = await SetAsync(id, stopped, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone pressed at the same moment. What they left is read anew, and most often is already so.
            db.ChangeTracker.Clear();
            found = await SetAsync(id, stopped, cancellationToken);
        }

        return found
            ? (await DiscountCodeReader.ReadAsync(
                db, db.DiscountCodes.AsNoTracking().Where(row => row.Id == id), calendar.Today(), cancellationToken)).Single()
            : Result.Failure<DiscountCodeResponse>(DiscountErrors.CodeNotFound);
    }

    /// <returns>Whether there is such a code.</returns>
    private async Task<bool> SetAsync(Guid id, bool stopped, CancellationToken cancellationToken)
    {
        var code = await db.DiscountCodes.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (code is null)
        {
            return false;
        }

        if (stopped)
        {
            code.Stop(time.GetUtcNow());
        }
        else
        {
            code.Resume();
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}
