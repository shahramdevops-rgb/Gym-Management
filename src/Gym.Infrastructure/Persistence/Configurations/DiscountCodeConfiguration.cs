using Gym.Application.Discounts;
using Gym.Domain.Discounts;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>The <c>discount_codes</c> table (BUSINESS_RULES.md §3 <i>Discount codes</i>).</summary>
public sealed class DiscountCodeConfiguration : IEntityTypeConfiguration<DiscountCode>
{
    public void Configure(EntityTypeBuilder<DiscountCode> builder)
    {
        builder.ToTable("discount_codes", table =>
        {
            // The one way a code is written, so the unique index below sees two spellings as one.
            table.HasCheckConstraint(
                "ck_discount_codes_code",
                $"code ~ '^[A-Z0-9]{{{DiscountCode.CodeMinLength},{DiscountCode.CodeMaxLength}}}$'");

            table.HasCheckConstraint(
                "ck_discount_codes_value",
                $"value = trunc(value) AND ((kind = 'Percent' AND value BETWEEN {DiscountCode.MinPercent} AND {DiscountCode.MaxPercent})"
                + $" OR (kind = 'Amount' AND value > 0 AND value <= {DiscountCode.MaxAmount}))");

            table.HasCheckConstraint("ck_discount_codes_max_uses", $"max_uses BETWEEN 1 AND {DiscountCode.MaxMaxUses}");
        });

        builder.Property(code => code.Code).HasMaxLength(DiscountCode.CodeMaxLength).IsRequired();
        builder.Property(code => code.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(code => code.Value).HasPrecision(18, 2);

        builder.HasIndex(code => code.Code).IsUnique().HasDatabaseName(DiscountConstraints.UniqueCode);

        builder.HasOne<Member>().WithMany().HasForeignKey(code => code.MemberId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(code => code.Version).IsRowVersion();
    }
}
