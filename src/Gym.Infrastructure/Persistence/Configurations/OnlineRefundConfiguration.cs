using Gym.Domain.Payments;
using Gym.Infrastructure.Identity;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>online_refunds</c> table: one row per payment at the gateway whose item was cancelled, until the
/// Owner has sent the money back and after (BUSINESS_RULES.md §17 <i>Cancelling and giving the money back</i>).
/// </summary>
public sealed class OnlineRefundConfiguration : IEntityTypeConfiguration<OnlineRefund>
{
    public void Configure(EntityTypeBuilder<OnlineRefund> builder)
    {
        builder.ToTable("online_refunds", table =>
        {
            table.HasCheckConstraint("ck_online_refunds_two_payments", "refund_payment_id <> payment_id");

            // The transfer is recorded whole: its number, when and by whom.
            table.HasCheckConstraint(
                "ck_online_refunds_sent", "num_nonnulls(tracking_number, sent_at, sent_by_user_id) IN (0, 3)");
        });

        builder.Property(refund => refund.TrackingNumber).HasMaxLength(Payment.ReferenceNumberMaxLength);

        // Restrict: part of the money's history, like the payments it stands between.
        builder.HasOne<OnlinePayment>().WithMany().HasForeignKey(refund => refund.OnlinePaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(refund => refund.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(refund => refund.RefundPaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(refund => refund.SentByUserId).OnDelete(DeleteBehavior.Restrict);

        // One payment is given back once, by one refund; the history finds the transfer by the refund.
        builder.HasIndex(refund => refund.PaymentId).IsUnique();
        builder.HasIndex(refund => refund.RefundPaymentId).IsUnique();

        builder.Property(refund => refund.Version).IsRowVersion();
    }
}
