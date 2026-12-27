using Gym.Domain.Cafe;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>online_payment_items</c> table: the debts one attempt at the gateway is for (BUSINESS_RULES.md §17
/// <i>Paying a debt</i>), each on exactly one item, as in <c>payments</c>.
/// </summary>
public sealed class OnlinePaymentItemConfiguration : IEntityTypeConfiguration<OnlinePaymentItem>
{
    public void Configure(EntityTypeBuilder<OnlinePaymentItem> builder)
    {
        builder.ToTable("online_payment_items", table =>
        {
            table.HasCheckConstraint(
                "ck_online_payment_items_one_target", "num_nonnulls(subscription_id, service_charge_id, cafe_order_id) = 1");

            table.HasCheckConstraint("ck_online_payment_items_amount_positive", "amount > 0");
        });

        builder.Property(item => item.Amount).HasPrecision(18, Payment.AmountDecimals);
        builder.Ignore(item => item.Kind);
        builder.Ignore(item => item.ItemId);

        // Restrict: what was paid for stays, as an item with a payment does.
        builder.HasOne<Subscription>().WithMany().HasForeignKey(item => item.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ServiceCharge>().WithMany().HasForeignKey(item => item.ServiceChargeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CafeOrder>().WithMany().HasForeignKey(item => item.CafeOrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
