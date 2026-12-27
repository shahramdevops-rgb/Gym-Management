namespace Gym.Application.History.SalesTotals;

/// <summary>
/// What a sales section comes to, over every sale its filters let through (BUSINESS_RULES.md §12
/// <i>Totals in the history</i>). Cancelled and voided sales count toward none of the figures.
/// </summary>
/// <param name="Amount">What the sales were sold for («مبلغ»).</param>
/// <param name="NetPaid">
/// Payments minus refunds on them («دریافتی»), by any method: what was paid from a wallet is paid (§18).
/// </param>
/// <param name="Remaining">
/// What is still owed («مانده»): each sale's amount minus its net paid, never below zero, added up.
/// </param>
/// <param name="PriorDebtPaid">
/// Money taken in the range on sales of the same kind and member that belong to a day before it
/// («پرداخت بدهی قبلی», roadmap 6.5.41): payments minus refunds, by when they were taken. Zero when
/// the range has no start, since then no sale is before it.
/// </param>
/// <param name="NetPaidWithPriorDebt">
/// The money taken in the range on the range's own sales and older ones together, payments minus
/// refunds by when they were taken («دریافتی با بدهی قبلی»): what the drawer and the card reader
/// took in for the section's sales, so the Owner can hold a day against them. For today it is
/// <paramref name="NetPaid"/> plus <paramref name="PriorDebtPaid"/> minus <paramref name="FromWallet"/>;
/// for a past day it leaves out what was paid later on that day's sales, which
/// <paramref name="NetPaid"/> counts.
/// </param>
/// <param name="FromWallet">
/// «از کیف پول»: how much of <paramref name="NetPaid"/> was paid from members' wallets, less what was
/// returned to them. That money came in with the wallet's charge, so it is in neither
/// <paramref name="PriorDebtPaid"/> nor <paramref name="NetPaidWithPriorDebt"/> (§18).
/// </param>
/// <param name="NetPaidWithPriorDebtOnline">
/// How much of <paramref name="NetPaidWithPriorDebt"/> members paid online (§17): neither the drawer
/// nor the card reader has it, so the Owner holding a day against them has to know it.
/// </param>
public sealed record SalesTotalsResponse(
    decimal Amount,
    decimal NetPaid,
    decimal Remaining,
    decimal PriorDebtPaid,
    decimal NetPaidWithPriorDebt,
    decimal NetPaidWithPriorDebtOnline,
    decimal FromWallet);
