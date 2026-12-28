using Gym.Application.Common;
using Gym.Application.History.ListSales;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Reports.GetFinancialReport;

/// <summary>
/// Revenue, sales, expenses and profit for a range and for the range before it
/// (BUSINESS_RULES.md §12 <i>Financial report</i>, roadmap 9.1). Owner only; the endpoint's policy
/// says so.
/// </summary>
/// <remarks>
/// <para>
/// Each range is read with one query for its payments and one for its expenses. Every breakdown
/// (by source, method, staff member, category, day) is then added up here from those same rows, so
/// the parts always add up to the totals: no two queries can disagree about which rows counted.
/// </para>
/// <para>
/// The payments come back as small rows rather than as sums because a day is a day in the gym's time
/// zone, and turning a moment into that day is done here with <see cref="TimeZoneInfo"/>, as the
/// chart under the map does (<c>TodayByHourHandler</c>), not with SQL that names the zone. A year of
/// one gym's payments is a few tens of thousands of rows of six columns, which is little to send.
/// </para>
/// <para>
/// Money is counted once, on the day it arrives (§18 <i>In the reports</i>). What a member pays from
/// their wallet arrived with the charge, so those rows are set apart as soon as they are read: no
/// figure of money received can count them by accident, and «از کیف پول» is added up from them.
/// </para>
/// <para>
/// What a cancel puts on a wallet moves no money either, but the money is no longer the item's: by source it
/// goes from the plan, هوازی or the cafe to «شارژ کیف پول», on the day of the cancel, and every other figure
/// stays as it is until the Owner gives it back.
/// </para>
/// </remarks>
public sealed class GetFinancialReportHandler(
    IAppDbContext db, IGymCalendar calendar, SaleRows saleRows, IUserNames users)
{
    /// <summary>
    /// The order the desk sees its methods in (§5 <i>Confirming money at the desk</i>), with «درگاه» (§17)
    /// after the two that reach the account as it does. Every method is here: one left out would be
    /// missing from «دریافتی» and the daily report without a word.
    /// </summary>
    private static readonly PaymentMethod[] MethodOrder =
        [PaymentMethod.Card, PaymentMethod.BankTransfer, PaymentMethod.Online, PaymentMethod.Cash];

    public async Task<FinancialReportResponse> Handle(GetFinancialReportQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // The validator has made sure both are there, in order, and at most a year apart.
        var from = query.From!.Value;
        var to = query.To!.Value;
        var length = to.DayNumber - from.DayNumber + 1;
        var previousFrom = from.AddDays(-length);
        var previousTo = from.AddDays(-1);

        var current = await LoadAsync(from, to, cancellationToken);
        var previous = await LoadAsync(previousFrom, previousTo, cancellationToken);

        var staffNames = await users.FullNamesAsync(
            current.Payments.Concat(previous.Payments).Select(payment => payment.ReceivedByUserId).OfType<Guid>().Distinct().ToList(),
            cancellationToken);
        var categoryNames = await CategoryNamesAsync(
            current.Expenses.Concat(previous.Expenses).Select(expense => expense.CategoryId).Distinct().ToList(),
            cancellationToken);

        return new FinancialReportResponse(
            Period(from, to, current, staffNames, categoryNames),
            Period(previousFrom, previousTo, previous, staffNames, categoryNames),
            Days(from, length, current));
    }

    private async Task<RangeData> LoadAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var start = calendar.StartOfDayUtc(from);
        var end = calendar.StartOfDayUtc(to.AddDays(1));

        // Every payment and refund of the range, those on a cancelled or voided item included: the
        // money did move (§12). What it was for is read with the payment, as the history does.
        var payments = await db.Payments
            .AsNoTracking()
            .Where(payment => payment.PaidAt >= start && payment.PaidAt < end)
            .Select(payment => new
            {
                payment.PaidAt,
                payment.Kind,
                payment.Amount,
                payment.Method,
                payment.ArrivedBy,
                payment.ReceivedByUserId,
                IsSingleSession = db.Subscriptions
                    .Where(subscription => subscription.Id == payment.SubscriptionId)
                    .Select(subscription => (bool?)subscription.IsSingleSession)
                    .FirstOrDefault(),
                ServiceKind = db.ServiceCharges
                    .Where(charge => charge.Id == payment.ServiceChargeId)
                    .Select(charge => (ServiceChargeKind?)charge.Kind)
                    .FirstOrDefault(),
                IsCafeOrder = payment.CafeOrderId != null,
            })
            .ToListAsync(cancellationToken);

        // Summed per day and category by the database: the breakdowns need nothing finer.
        var expenses = await db.Expenses
            .AsNoTracking()
            .Where(expense => expense.VoidedAt == null && expense.ExpenseDate >= from && expense.ExpenseDate <= to)
            .GroupBy(expense => new { expense.ExpenseDate, expense.CategoryId })
            .Select(group => new ExpenseSum(group.Key.ExpenseDate, group.Key.CategoryId, group.Sum(expense => expense.Amount)))
            .ToListAsync(cancellationToken);

        var liveSales = saleRows.Matching(new SalesInRange(from, to))
            .Where(sale => sale.UndoneAt == null);

        // «فروش» on the dashboard leaves فروشگاه, آنالیز and متفرقه out (decided with the developer,
        // 1405/07/14 and 1405/07/15); they are still counted below, in each source's «sold».
        var gymSales = liveSales
            .Where(sale => sale.Source != SaleSource.Miscellaneous
                && sale.Source != SaleSource.Analysis
                && sale.Source != SaleSource.Other);
        var sales = await gymSales.SumAsync(sale => sale.Amount, cancellationToken);

        // How much of those same sales has been paid so far, refunds taken off, whenever it was
        // paid; the rest of «فروش» is still owed («نسیه»). Decided with the developer, 1405/07/14,
        // so that «فروش» is never read as money that should be in the drawer.
        var salesPaid = await gymSales.SumAsync(sale => sale.NetPaid, cancellationToken);

        // The same sales, counted, priced and with what has been paid on them per kind (§12
        // *Financial report*: «تعداد فروش», and the figures of «خرید پلن» and «تک‌جلسه‌ای» with
        // their «پرداخت‌شده» and «نسیه», by the day each was sold, 1405/07/14).
        var soldByKind = await liveSales
            .GroupBy(sale => sale.Source)
            .Select(group => new
            {
                Source = group.Key,
                Count = group.Count(),
                Amount = group.Sum(sale => sale.Amount),
                Paid = group.Sum(sale => sale.NetPaid),
            })
            .ToDictionaryAsync(row => row.Source, row => new Sold(row.Count, row.Amount, row.Paid), cancellationToken);

        // The union knows a plan, not a single visit, so the single visits among those plans are
        // counted on their own, with the union's own rule: sold in the range, not cancelled.
        var singleVisits = db.Subscriptions
            .AsNoTracking()
            .Where(subscription => subscription.IsSingleSession &&
                subscription.CancelledAt == null &&
                subscription.CreatedAt >= start &&
                subscription.CreatedAt < end);
        var singleVisitsSold = new Sold(
            await singleVisits.CountAsync(cancellationToken),
            await singleVisits.SumAsync(subscription => subscription.Price, cancellationToken),
            await singleVisits
                .Select(subscription => db.Payments
                    .Where(payment => payment.SubscriptionId == subscription.Id)
                    .Sum(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount))
                .SumAsync(cancellationToken));

        // A free plan is not a sale (§4 Free plan, task 6.5.39): it is taken off the count of plans
        // sold, with the union's own rule. Its amount and what is paid on it are 0, so the money is
        // the same either way.
        var freePlansSold = await db.Subscriptions
            .AsNoTracking()
            .CountAsync(
                subscription => subscription.IsFree &&
                    subscription.CancelledAt == null &&
                    subscription.CreatedAt >= start &&
                    subscription.CreatedAt < end,
                cancellationToken);

        var plansSold = soldByKind.GetValueOrDefault(SaleSource.Subscription) ?? Sold.None;
        var sold = new Dictionary<RevenueSource, Sold>
        {
            [RevenueSource.Membership] = new(
                plansSold.Count - singleVisitsSold.Count - freePlansSold,
                plansSold.Amount - singleVisitsSold.Amount,
                plansSold.Paid - singleVisitsSold.Paid),
            [RevenueSource.SingleSession] = singleVisitsSold,
            [RevenueSource.Cardio] = soldByKind.GetValueOrDefault(SaleSource.Cardio) ?? Sold.None,
            [RevenueSource.Miscellaneous] = soldByKind.GetValueOrDefault(SaleSource.Miscellaneous) ?? Sold.None,
            [RevenueSource.Analysis] = soldByKind.GetValueOrDefault(SaleSource.Analysis) ?? Sold.None,
            [RevenueSource.Other] = soldByKind.GetValueOrDefault(SaleSource.Other) ?? Sold.None,
            [RevenueSource.Cafe] = soldByKind.GetValueOrDefault(SaleSource.CafeOrder) ?? Sold.None,
        };

        // Set apart first: none of these three may be taken for another.
        var movedToWallets = payments
            .Where(payment => payment.ArrivedBy is not null)
            .Select(payment => new MovedToWallet(
                RevenueSources.Of(payment.IsSingleSession, payment.ServiceKind, payment.IsCafeOrder), payment.Amount))
            .ToList();
        var facts = payments
            .Where(payment => payment.ArrivedBy is null)
            .Select(payment => new PaymentFact(
                calendar.DayOf(payment.PaidAt),
                payment.Kind == PaymentKind.Payment ? payment.Amount : 0m,
                payment.Kind == PaymentKind.Refund ? payment.Amount : 0m,
                payment.Method,
                payment.ReceivedByUserId,
                RevenueSources.Of(payment.IsSingleSession, payment.ServiceKind, payment.IsCafeOrder)))
            .ToLookup(payment => payment.Method == PaymentMethod.Wallet);

        return new RangeData(
            facts[false].ToList(),
            facts[true].ToList(),
            movedToWallets,
            expenses,
            sales,
            salesPaid,
            sold);
    }

    private static FinancialPeriodResponse Period(
        DateOnly from,
        DateOnly to,
        RangeData data,
        IReadOnlyDictionary<Guid, string> staffNames,
        IReadOnlyDictionary<Guid, string> categoryNames)
    {
        var revenue = Flow(data.Payments);

        var bySource = Enum.GetValues<RevenueSource>()
            .Select(source =>
            {
                var sold = data.Sold.GetValueOrDefault(source) ?? Sold.None;
                return new RevenueBySourceResponse(
                    source,
                    MoneyOf(source, data),
                    Flow(data.PaidFromWallets.Where(payment => payment.Source == source)).Net,
                    sold.Count,
                    sold.Amount,
                    sold.Paid,
                    sold.Amount - sold.Paid);
            })
            .ToList();

        var byMethod = ByMethod(data.Payments);

        // «دریافتی», what should be in the drawer, the card reader and the account, and apart from
        // it the money of فروشگاه and آنالیز, and of متفرقه on its own card, which belongs to someone
        // else (decided with the developer, 1405/07/14 and 1405/07/15).
        var receivedByMethod = ByMethod(data.Payments.Where(payment => !IsSomeoneElses(payment.Source)));
        var shopAndAnalysisByMethod = ByMethod(data.Payments.Where(payment =>
            payment.Source is RevenueSource.Miscellaneous or RevenueSource.Analysis));
        var otherByMethod = ByMethod(data.Payments.Where(payment => payment.Source == RevenueSource.Other));

        var byStaff = data.Payments
            .GroupBy(payment => payment.ReceivedByUserId)
            .Select(group => new RevenueByStaffResponse(
                group.Key, group.Key is { } userId ? staffNames.GetValueOrDefault(userId) ?? string.Empty : string.Empty, Flow(group)))
            .OrderByDescending(row => row.Money.Net)
            .ThenBy(row => row.FullName, StringComparer.Ordinal)
            .ToList();

        var byCategory = data.Expenses
            .GroupBy(expense => expense.CategoryId)
            .Select(group => new ExpensesByCategoryResponse(
                group.Key,
                categoryNames.GetValueOrDefault(group.Key) ?? string.Empty,
                group.Sum(expense => expense.Amount)))
            .OrderByDescending(row => row.Amount)
            .ThenBy(row => row.Name, StringComparer.Ordinal)
            .ToList();

        var expenses = byCategory.Sum(row => row.Amount);

        // «سود خالص» is the gym's own revenue minus every expense: فروشگاه, آنالیز and متفرقه are
        // left out, as they are out of «فروش» (decided with the developer, 1405/07/14 and 1405/07/15).
        var ownRevenue = bySource
            .Where(row => !IsSomeoneElses(row.Source))
            .Sum(row => row.Money.Net);

        return new FinancialPeriodResponse(
            from,
            to,
            revenue,
            bySource,
            byMethod,
            receivedByMethod,
            shopAndAnalysisByMethod,
            otherByMethod,
            byStaff,
            data.Sales,
            data.SalesPaid,
            data.Sales - data.SalesPaid,
            expenses,
            byCategory,
            ownRevenue - expenses);
    }

    /// <summary>
    /// What came in and went out for one source, what cancels moved from it to a wallet included. Added up over
    /// the sources they cancel out, so the sources still add up to the whole.
    /// </summary>
    private static MoneyFlowResponse MoneyOf(RevenueSource source, RangeData data)
    {
        var flow = Flow(data.Payments.Where(payment => payment.Source == source));
        var toWallets = source == RevenueSource.WalletCharge ? data.MovedToWallets.Sum(moved => moved.Amount) : 0m;
        var moved = data.MovedToWallets.Where(moved => moved.From == source).Sum(moved => moved.Amount);

        return new MoneyFlowResponse(flow.Received + toWallets, flow.Refunded + moved, flow.Net + toWallets - moved);
    }

    /// <summary>Every method in <see cref="MethodOrder"/>, each with what came in and went back out.</summary>
    private static List<RevenueByMethodResponse> ByMethod(IEnumerable<PaymentFact> payments)
    {
        var list = payments.ToList();

        return MethodOrder
            .Select(method => new RevenueByMethodResponse(method, Flow(list.Where(payment => payment.Method == method))))
            .ToList();
    }

    /// <summary>
    /// فروشگاه, آنالیز and متفرقه: someone else's business, run at the gym's desk (1405/07/14,
    /// متفرقه 1405/07/15).
    /// </summary>
    private static bool IsSomeoneElses(RevenueSource source) =>
        source is RevenueSource.Miscellaneous or RevenueSource.Analysis or RevenueSource.Other;

    private static List<FinancialDayResponse> Days(DateOnly from, int length, RangeData data)
    {
        var revenueByDay = data.Payments
            .GroupBy(payment => payment.Day)
            .ToDictionary(group => group.Key, group => Flow(group).Net);
        var expensesByDay = data.Expenses
            .GroupBy(expense => expense.Date)
            .ToDictionary(group => group.Key, group => group.Sum(expense => expense.Amount));

        return Enumerable.Range(0, length)
            .Select(offset => from.AddDays(offset))
            .Select(day => new FinancialDayResponse(
                day, revenueByDay.GetValueOrDefault(day), expensesByDay.GetValueOrDefault(day)))
            .ToList();
    }

    private static MoneyFlowResponse Flow(IEnumerable<PaymentFact> payments)
    {
        decimal received = 0m, refunded = 0m;
        foreach (var payment in payments)
        {
            received += payment.Received;
            refunded += payment.Refunded;
        }

        return new MoneyFlowResponse(received, refunded, received - refunded);
    }

    private async Task<IReadOnlyDictionary<Guid, string>> CategoryNamesAsync(
        List<Guid> categoryIds, CancellationToken cancellationToken) =>
            await db.ExpenseCategories
                .AsNoTracking()
                .Where(category => categoryIds.Contains(category.Id))
                .ToDictionaryAsync(category => category.Id, category => category.Name, cancellationToken);

    /// <summary>One payment or refund, as the breakdowns need it.</summary>
    private sealed record PaymentFact(
        DateOnly Day,
        decimal Received,
        decimal Refunded,
        PaymentMethod Method,
        Guid? ReceivedByUserId,
        RevenueSource Source);

    /// <summary>What a cancel put on a wallet that had not come from one (§18).</summary>
    private sealed record MovedToWallet(RevenueSource From, decimal Amount);

    private sealed record ExpenseSum(DateOnly Date, Guid CategoryId, decimal Amount);

    /// <param name="Payments">The money that came in and went back out, wallets' charges included.</param>
    /// <param name="PaidFromWallets">
    /// What was paid from a wallet, and what of it was returned to one: it moved no money, so it is in no
    /// figure of money received (§18).
    /// </param>
    /// <param name="MovedToWallets">
    /// Money that had been paid some other way and went on a wallet when its item was cancelled.
    /// </param>
    private sealed record RangeData(
        List<PaymentFact> Payments,
        List<PaymentFact> PaidFromWallets,
        List<MovedToWallet> MovedToWallets,
        List<ExpenseSum> Expenses,
        decimal Sales,
        decimal SalesPaid,
        IReadOnlyDictionary<RevenueSource, Sold> Sold);

    /// <summary>How many of one kind were sold in a range, and their price.</summary>
    private sealed record Sold(int Count, decimal Amount, decimal Paid)
    {
        public static readonly Sold None = new(0, 0m, 0m);
    }

    /// <summary>Every sale of a range, whoever bought it and whatever it was (§12 <i>Sales in the history</i>).</summary>
    private sealed record SalesInRange(
        DateOnly? From,
        DateOnly? To,
        Guid? MemberId = null,
        SaleSource? Source = null,
        SalePaidFilter? Paid = null) : ISalesFilter;
}
