using Gym.Domain.Discounts;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>online_payments</c> table: one row per attempt to pay online, for a plan (BUSINESS_RULES.md
/// §17, ADR 0012) or to charge a wallet (§18). The money itself is in <c>payments</c>.
/// </summary>
public sealed class OnlinePaymentConfiguration : IEntityTypeConfiguration<OnlinePayment>
{
    public void Configure(EntityTypeBuilder<OnlinePayment> builder)
    {
        builder.ToTable("online_payments", table =>
        {
            table.HasCheckConstraint(
                "ck_online_payments_status",
                "status IN ('Open', 'Paid', 'Failed', 'NotAccepted')");

            table.HasCheckConstraint(
                "ck_online_payments_session_count",
                $"session_count BETWEEN {Subscription.MinSessionCount} AND {Subscription.MaxSessionCount}");

            table.HasCheckConstraint("ck_online_payments_amount_positive", "amount > 0");

            // A plan has its sessions and their price, a wallet's charge has neither (§18). Only a plan
            // is cancelled, so only its money is owed back from here.
            table.HasCheckConstraint(
                "ck_online_payments_plan_or_charge",
                "(session_count IS NULL) = (session_price IS NULL) AND (session_count IS NOT NULL OR refund_payment_id IS NULL)");

            // §17: the amount is the plan's price as the payment started, less a discount code's (§3). Of a
            // charge there is nothing to compare, and a check constraint lets an unknown through.
            table.HasCheckConstraint(
                "ck_online_payments_amount_is_the_price",
                "amount = session_count * session_price - discount_amount");

            table.HasCheckConstraint(
                "ck_online_payments_discount",
                "(discount_code_id IS NULL AND discount_amount = 0) OR (discount_code_id IS NOT NULL AND discount_amount > 0)");

            // A paid attempt has its money written, and no other has.
            table.HasCheckConstraint("ck_online_payments_paid_with_payment", "(status = 'Paid') = (payment_id IS NOT NULL)");

            // Without the gateway's name nobody was sent to the bank, so nothing can have been paid.
            table.HasCheckConstraint(
                "ck_online_payments_paid_at_the_bank",
                "authority IS NOT NULL OR (status IN ('Open', 'Failed') AND accepted_at IS NULL)");

            // The money is accepted before it is recorded, and never of an attempt closed without it.
            table.HasCheckConstraint(
                "ck_online_payments_accepted_at",
                "(status <> 'Paid' OR accepted_at IS NOT NULL) AND (accepted_at IS NULL OR status IN ('Open', 'Paid'))");

            table.HasCheckConstraint("ck_online_payments_settled_at", "(status = 'Open') = (settled_at IS NULL)");

            // §17 «Cancelling and giving the money back»: only money that came can go back.
            table.HasCheckConstraint(
                "ck_online_payments_refund_of_paid",
                "refund_payment_id IS NULL OR (status = 'Paid' AND refund_payment_id <> payment_id)");

            // The transfer is recorded whole (its number, when and by whom) and only for a refund.
            table.HasCheckConstraint(
                "ck_online_payments_refund_sent",
                "num_nonnulls(refund_tracking_number, refund_sent_at, refund_sent_by_user_id) IN (0, 3) AND (refund_sent_at IS NULL OR refund_payment_id IS NOT NULL)");
        });

        builder.Property(payment => payment.SessionPrice).HasPrecision(18, Payment.AmountDecimals);
        builder.Property(payment => payment.Amount).HasPrecision(18, Payment.AmountDecimals);
        builder.Property(payment => payment.DiscountAmount).HasPrecision(18, Payment.AmountDecimals);
        builder.Property(payment => payment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(payment => payment.Authority).HasMaxLength(OnlinePayment.AuthorityMaxLength);
        builder.Property(payment => payment.ReferenceNumber).HasMaxLength(Payment.ReferenceNumberMaxLength);
        builder.Property(payment => payment.CardNumber).HasMaxLength(OnlinePayment.CardNumberMaxLength);
        builder.Property(payment => payment.RefundTrackingNumber).HasMaxLength(Payment.ReferenceNumberMaxLength);

        // Restrict: an attempt is part of the money's history, like the payment it led to.
        builder.HasOne<Member>().WithMany().HasForeignKey(payment => payment.MemberId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(payment => payment.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(payment => payment.RefundPaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(payment => payment.RefundSentByUserId).OnDelete(DeleteBehavior.Restrict);

        // Read as the holds of a code: the payments of it that are still open (§3).
        builder.HasOne<DiscountCode>().WithMany().HasForeignKey(payment => payment.DiscountCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(payment => payment.Discount);

        // The two that keep money from being written twice. The bank's reference is not unique on
        // purpose: a number given twice must never stop real money from being recorded (§17).
        builder.HasIndex(payment => payment.Authority).IsUnique();
        builder.HasIndex(payment => payment.PaymentId).IsUnique();

        // One refund gives back one purchase; the history finds the transfer by it too.
        builder.HasIndex(payment => payment.RefundPaymentId).IsUnique();

        // What the background jobs look for.
        builder.HasIndex(payment => payment.StartedAt).HasFilter("status IN ('Open', 'Failed')");

        builder.Property(payment => payment.Version).IsRowVersion();
    }
}
