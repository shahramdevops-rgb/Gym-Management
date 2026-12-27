namespace Gym.Application.History.PaymentTotals;

/// <summary>
/// What the «پرداخت‌ها» section comes to, over every payment and refund its filters let through
/// (BUSINESS_RULES.md §12 <i>Totals in the history</i>).
/// </summary>
/// <param name="Received">
/// The payments («دریافتی»): money that came in, wallets' charges included, and never what was paid
/// from a wallet (§18).
/// </param>
/// <param name="Refunded">The refunds («بازگشت»), as a positive figure.</param>
/// <param name="Net">Payments minus refunds («خالص»).</param>
/// <param name="FromWallet">
/// «از کیف پول»: the listed rows paid from a wallet, less those returned to one. They are in none of
/// the other three, so without it the rows would not add up to the totals (§18).
/// </param>
/// <param name="ToWallet">
/// «رفته به کیف پول»: what the listed cancels put on a wallet of money paid some other way. It did not leave
/// the gym, so it is in none of the others either (§18 <i>What is cancelled goes to the wallet first</i>).
/// </param>
public sealed record PaymentTotalsResponse(decimal Received, decimal Refunded, decimal Net, decimal FromWallet, decimal ToWallet);
