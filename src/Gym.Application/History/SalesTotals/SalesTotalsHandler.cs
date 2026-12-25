using Gym.Application.Common;
using Gym.Application.History.ListSales;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.History.SalesTotals;

/// <summary>
/// The totals row under a sales section (BUSINESS_RULES.md §12 <i>Totals in the history</i>, roadmap
/// 6.5.32), and the money taken in the range, on older sales and on all of them, beside it (roadmap
/// 6.5.41). Owner only; the endpoint's policy says so.
/// </summary>
/// <remarks>
/// The sales come from <see cref="SaleRows"/>, the same query the list pages through, and are
/// summed by the database: adding them up here would mean loading every sale of the range.
/// </remarks>
public sealed class SalesTotalsHandler(SaleRows saleRows, IAppDbContext db, IGymCalendar calendar)
{
    public async Task<SalesTotalsResponse> Handle(SalesTotalsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // A cancelled or voided sale owes nothing and its money came back as a refund (§5).
        // Grouping on a constant turns the three sums into one SELECT; no sale means no group.
        var totals = await saleRows.Matching(query)
            .Where(sale => sale.UndoneAt == null)
            .GroupBy(sale => 1)
            .Select(sales => new
            {
                Amount = sales.Sum(sale => sale.Amount),
                NetPaid = sales.Sum(sale => sale.NetPaid),
                // Never below zero per sale, as a member's debt (§5): an overpaid sale owes nothing
                // and does not cancel out what another still owes.
                Remaining = sales.Sum(sale => sale.NetPaid < sale.Amount ? sale.Amount - sale.NetPaid : 0m),
            })
            // Single, not First: there is one group or none, and EF warns about a First with no order
            // (task 11.3, production logs).
            .SingleOrDefaultAsync(cancellationToken);

        // «پرداخت بدهی قبلی»: the money of the range on sales of the days before it. With no start,
        // every sale is inside the range and none is before it.
        var priorDebtPaid = query.From is { } from
            ? (await TakenInRangeAsync(query with { From = null, To = from.AddDays(-1) }, query, cancellationToken)).Net
            : 0m;

        // «دریافتی با بدهی قبلی»: the money of the range on the range's own sales and the older ones
        // together, what the drawer and the card reader took in for them (the developer, 1405/09/23).
        // Not «دریافتی» + the above: «دریافتی» also counts what was paid after the range on its sales.
        var takenInRange = await TakenInRangeAsync(query with { From = null }, query, cancellationToken);

        // «از کیف پول»: how much of «دریافتی» was paid from a wallet, whenever it was paid, as
        // «دریافتی» itself counts. It says why the day's sales and the drawer differ (§18).
        var fromWallet = await NetPaidOnAsync(
            query, db.Payments.AsNoTracking().Where(payment => payment.Method == PaymentMethod.Wallet), cancellationToken);

        return new SalesTotalsResponse(
            totals?.Amount ?? 0m,
            totals?.NetPaid ?? 0m,
            totals?.Remaining ?? 0m,
            priorDebtPaid,
            takenInRange.Net,
            takenInRange.Online,
            fromWallet.Net);
    }

    /// <summary>
    /// Payments minus refunds taken in <paramref name="range"/>'s dates, by <c>PaidAt</c> in the
    /// gym's time zone like the payments section, on the live sales <paramref name="sales"/> lets
    /// through (§12 <i>Totals in the history</i>, roadmap 6.5.41). The sales go through the section's
    /// own filters (kind, member, «وضعیت پرداخت»); a cancelled or voided one counts toward nothing.
    /// Neither does a wallet: what is paid from one came in with its charge, and a charge is on no
    /// sale (§18 <i>In the reports</i>, decided by the developer, 1405/10/03). With it, how much of that
    /// came online (§17), which is in neither the drawer nor the card reader.
    /// </summary>
    private async Task<Taken> TakenInRangeAsync(
        SalesTotalsQuery sales, SalesTotalsQuery range, CancellationToken cancellationToken)
    {
        var payments = db.Payments.AsNoTracking().Where(payment => payment.Method != PaymentMethod.Wallet);

        if (range.From is { } from)
        {
            var start = calendar.StartOfDayUtc(from);
            payments = payments.Where(payment => payment.PaidAt >= start);
        }

        if (range.To is { } to)
        {
            var end = calendar.StartOfDayUtc(to.AddDays(1));
            payments = payments.Where(payment => payment.PaidAt < end);
        }

        return await NetPaidOnAsync(sales, payments, cancellationToken);
    }

    /// <summary>
    /// Payments minus refunds among <paramref name="payments"/> on the live sales
    /// <paramref name="sales"/> lets through, and the part of it paid online.
    /// </summary>
    private async Task<Taken> NetPaidOnAsync(
        SalesTotalsQuery sales, IQueryable<Payment> payments, CancellationToken cancellationToken)
    {
        var saleIds = saleRows.Matching(sales)
            .Where(sale => sale.UndoneAt == null)
            .Select(sale => sale.Id);

        // A payment points at no more than one sale, and the three tables' ids are UUIDs that never
        // meet, so matching any of its three links finds the sale it belongs to.
        // Two groups at most, online or not, so both figures are one query.
        var sums = await payments
            .Where(payment => saleIds.Any(id =>
                id == payment.SubscriptionId || id == payment.ServiceChargeId || id == payment.CafeOrderId))
            .GroupBy(payment => payment.Method == PaymentMethod.Online)
            .Select(group => new
            {
                IsOnline = group.Key,
                Net = group.Sum(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount),
            })
            .ToListAsync(cancellationToken);

        return new Taken(sums.Sum(sum => sum.Net), sums.Where(sum => sum.IsOnline).Sum(sum => sum.Net));
    }

    /// <summary>Money taken, and the part of it paid online.</summary>
    private sealed record Taken(decimal Net, decimal Online);
}
