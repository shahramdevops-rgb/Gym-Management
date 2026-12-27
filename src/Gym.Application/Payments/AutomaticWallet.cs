using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Domain.Payments;

namespace Gym.Application.Payments;

/// <summary>
/// What a member's wallet pays without anyone asking it to (BUSINESS_RULES.md §18 <i>By itself</i>): what
/// they buy at the desk, as it is recorded, and what they already owed, as the wallet is charged.
/// </summary>
/// <remarks>
/// <para>
/// Every row is an ordinary payment by the method Wallet, so debt, refunds, voids and cancellations work
/// on it unchanged. The caller holds the member's lock and saves, so a sale and its money are written
/// together or not at all.
/// </para>
/// <para>
/// As in <see cref="WalletSpending"/>, the Owner's switch is not asked: it stops charging, while a balance
/// stays its member's money.
/// </para>
/// </remarks>
public static class AutomaticWallet
{
    /// <summary>
    /// Pays an item just added to the context from its member's wallet: all of <paramref name="owed"/>, or
    /// what the wallet holds when that is less. The rest stays a debt.
    /// </summary>
    /// <returns>What was taken; zero when the wallet is empty or does not pay for this (فروشگاه).</returns>
    public static async Task<decimal> PayForAsync(
        IAppDbContext db, Guid memberId, PaidItem item, Guid itemId, decimal owed,
        Guid userId, DateTimeOffset paidAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(item);

        if (owed <= 0 || !WalletRules.CanPayFor(item.Kind, item.ServiceKind))
        {
            return 0m;
        }

        var amount = Math.Min(owed, await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken));
        if (amount <= 0)
        {
            return 0m;
        }

        var registered = item.Kind switch
        {
            PaymentTargetKind.Subscription => Payment.RegisterForSubscription(
                itemId, amount, PaymentMethod.Wallet, referenceNumber: null, userId, paidAt, memberId),
            PaymentTargetKind.ServiceCharge => Payment.RegisterForServiceCharge(
                itemId, amount, PaymentMethod.Wallet, referenceNumber: null, userId, paidAt, memberId),
            PaymentTargetKind.CafeOrder => Payment.RegisterForCafeOrder(
                itemId, amount, PaymentMethod.Wallet, referenceNumber: null, userId, paidAt, memberId),
            _ => throw new InvalidOperationException($"Unknown payment target kind {item.Kind}."),
        };
        if (registered.IsFailure)
        {
            // Both figures it is the least of were valid amounts already.
            throw new InvalidOperationException($"A wallet's payment could not be written: {registered.Error.Code}.");
        }

        db.Payments.Add(registered.Value);

        return amount;
    }

    /// <summary>
    /// Pays the member's open debts out of the wallet that <paramref name="charge"/> has just filled, in the
    /// order §5 settles them. The charge itself is added, not saved.
    /// </summary>
    /// <param name="balance">What the wallet holds with the charge on it.</param>
    /// <returns>What each item received; empty when nothing a wallet pays for was owed.</returns>
    public static async Task<IReadOnlyList<SettlementShare>> SettleDebtsAsync(
        IAppDbContext db, Payment charge, decimal balance, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(charge);

        var debts = await PayableDebtsAsync(db, charge.WalletMemberId!.Value, cancellationToken);
        if (debts.Count == 0)
        {
            return [];
        }

        var shares = SettlementAllocator.Allocate(debts, Math.Min(balance, debts.Sum(item => item.Outstanding))).Value;
        db.Payments.AddRange(shares.Select(share => charge.PayDebt(share.Item.Kind, share.Item.Id, share.Amount)));

        return shares;
    }

    /// <summary>What a charge would pay at once: the member's debts a wallet pays for, added up.</summary>
    public static async Task<decimal> GetPayableDebtAsync(
        IAppDbContext db, Guid memberId, CancellationToken cancellationToken) =>
        (await PayableDebtsAsync(db, memberId, cancellationToken)).Sum(item => item.Outstanding);

    private static async Task<List<SettlementItem>> PayableDebtsAsync(
        IAppDbContext db, Guid memberId, CancellationToken cancellationToken) =>
        (await MemberDebt.GetItemsAsync(db, memberId, cancellationToken))
            .Where(item => WalletRules.CanPayFor(item.Kind, item.ServiceKind))
            .Select(item => new SettlementItem(item.Kind, item.Id, item.StartDate, item.Outstanding))
            .ToList();
}
