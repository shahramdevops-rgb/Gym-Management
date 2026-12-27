using Gym.Domain.Cafe;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>payments</c> table. The rules live in <see cref="Payment"/>; the database repeats
/// every one it can check.
/// </summary>
public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", table =>
        {
            // BUSINESS_RULES.md §5: a payment belongs to exactly one of a subscription, a cafe
            // order or a service charge. num_nonnulls ships with Postgres; no cafe_order_id is
            // ever set before Phase 7 adds cafe orders, but the constraint holds for all three.
            // Since §18 a payment may be on no item instead, when it charges a member's wallet or
            // gives its money back. Whose wallet it is stands on exactly the rows that move one:
            // those, and an item paid from the wallet (ADR 0013).
            table.HasCheckConstraint(
                "ck_payments_one_target",
                "(num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 1 "
                + "AND (method = 'Wallet') = (wallet_member_id IS NOT NULL)) "
                + "OR (num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 0 "
                + "AND wallet_member_id IS NOT NULL AND method <> 'Wallet' AND settlement_id IS NULL)");

            table.HasCheckConstraint("ck_payments_amount_positive", "amount > 0");

            // The desk's key is on a wallet's charge and giving back only (§18), the rows on no item.
            table.HasCheckConstraint(
                "ck_payments_wallet_request_only_for_wallet",
                "wallet_request_id IS NULL OR num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 0");

            // A refund's reason explains what is being undone; a payment has none.
            table.HasCheckConstraint("ck_payments_refund_reason", "kind = 'Payment' OR reason IS NOT NULL");

            // Nobody at the desk received what a member paid by themselves: online, always (§17), and
            // from their wallet for a plan they bought in the app or a debt their online charge paid at
            // once, which is one of a settlement (§18; at the desk the same row names who entered it).
            // Every other row names a staff user, every refund included.
            table.HasCheckConstraint(
                "ck_payments_received_by",
                "CASE WHEN received_by_user_id IS NULL "
                + "THEN kind = 'Payment' AND (method = 'Online' OR (method = 'Wallet' AND (subscription_id IS NOT NULL OR settlement_id IS NOT NULL))) "
                + "ELSE NOT (kind = 'Payment' AND method = 'Online') END");

            // A refund is never part of a «تسویه یکجا» (BUSINESS_RULES.md §5): each row of one is
            // refunded on its own.
            table.HasCheckConstraint("ck_payments_settlement_payment_only", "settlement_id IS NULL OR kind = 'Payment'");

            // How the money of something cancelled had come stands only where it goes on a wallet without
            // having come from one (§18).
            table.HasCheckConstraint(
                "ck_payments_arrived_by",
                "arrived_by IS NULL OR (kind = 'Refund' AND method = 'Wallet' AND arrived_by <> 'Wallet')");

            // What never came is undone by the desk's own method, on the item it was entered for (§18).
            table.HasCheckConstraint(
                "ck_payments_undoes",
                "undoes_payment_id IS NULL OR (kind = 'Refund' AND method IN ('Cash', 'Card', 'BankTransfer') "
                + "AND num_nonnulls(subscription_id, cafe_order_id, service_charge_id) = 1)");

            // The gateway gives nothing back by itself, so no money leaves «از درگاه»: it goes on the wallet
            // and is given back from there (§17, §18).
            table.HasCheckConstraint("ck_payments_no_refund_online", "kind = 'Payment' OR method <> 'Online'");
        });

        builder.Property(payment => payment.Amount).HasPrecision(18, Payment.AmountDecimals);
        builder.Property(payment => payment.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(payment => payment.Method).HasConversion<string>().HasMaxLength(20);
        builder.Property(payment => payment.ArrivedBy).HasConversion<string>().HasMaxLength(20);
        builder.Property(payment => payment.ReferenceNumber).HasMaxLength(Payment.ReferenceNumberMaxLength);
        builder.Property(payment => payment.Reason).HasMaxLength(Payment.ReasonMaxLength);

        // Restrict: a payment is a financial record and must never disappear with the thing it
        // paid for.
        builder.HasOne<Subscription>().WithMany().HasForeignKey(payment => payment.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ServiceCharge>().WithMany().HasForeignKey(payment => payment.ServiceChargeId).OnDelete(DeleteBehavior.Restrict);

        // Missing until task 11.3: the cafe orders of Phase 7 came after this configuration, and
        // only the code checked that a cafe payment's order exists. Production had no payment
        // without its order when it was added, so the migration refused no row.
        builder.HasOne<CafeOrder>().WithMany().HasForeignKey(payment => payment.CafeOrderId).OnDelete(DeleteBehavior.Restrict);

        // Members are deactivated, never deleted, and a wallet's rows are financial records.
        builder.HasOne<Member>().WithMany().HasForeignKey(payment => payment.WalletMemberId).OnDelete(DeleteBehavior.Restrict);

        // Users are deactivated, never deleted, so a user who received payments can never disappear.
        builder.HasOne<User>().WithMany().HasForeignKey(payment => payment.ReceivedByUserId).OnDelete(DeleteBehavior.Restrict);

        // A payment history and a net-paid calculation filter by one of these three columns.
        // CafeOrderId's came only in task 11.3: without it, every member's debt read the whole
        // payments table once per cafe order, 18 seconds with three years of data
        // (docs/performance-review.md).
        builder.HasIndex(payment => payment.SubscriptionId);
        builder.HasIndex(payment => payment.ServiceChargeId);
        builder.HasIndex(payment => payment.CafeOrderId);

        // A balance is the sum of one member's rows (§18). Most payments move no wallet.
        builder.HasIndex(payment => payment.WalletMemberId).HasFilter("wallet_member_id IS NOT NULL");

        // The same charge or giving back sent twice is written once (§18). The handler looks for the key
        // first, under the member's lock; this holds it whatever the code does.
        builder.HasIndex(payment => payment.WalletRequestId).IsUnique().HasFilter("wallet_request_id IS NOT NULL");

        // One payment is undone once (§18), whatever the code does.
        builder.HasOne<Payment>().WithMany().HasForeignKey(payment => payment.UndoesPaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(payment => payment.UndoesPaymentId).IsUnique().HasFilter("undoes_payment_id IS NOT NULL");

        // Not a rule, only speed: the gym's payment history reads a range of PaidAt moments, newest
        // first (BUSINESS_RULES.md §12 History), and the revenue reports will read the same range.
        builder.HasIndex(payment => payment.PaidAt);

        // The history sums each settlement's rows for its header (§12 History). Most payments are
        // taken on their own, so only the rows that belong to a settlement are indexed.
        builder.HasIndex(payment => payment.SettlementId).HasFilter("settlement_id IS NOT NULL");
    }
}
