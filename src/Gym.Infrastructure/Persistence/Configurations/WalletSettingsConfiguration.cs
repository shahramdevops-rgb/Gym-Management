using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>wallet_settings</c> table: one row, seeded by the migration switched off and with no limit
/// (BUSINESS_RULES.md §18 <i>The limits</i>). The rules live in <see cref="WalletSettings"/>; the
/// database repeats every one it can check. Whether a wallet holds the largest plan it cannot: the
/// price is in another table.
/// </summary>
public sealed class WalletSettingsConfiguration : IEntityTypeConfiguration<WalletSettings>
{
    public void Configure(EntityTypeBuilder<WalletSettings> builder)
    {
        builder.ToTable("wallet_settings", table =>
        {
            // One row, ever: the id is fixed, so a second row cannot be inserted even by hand.
            table.HasCheckConstraint("ck_wallet_settings_single_row", $"id = '{WalletSettings.TheId}'");

            table.HasCheckConstraint(
                "ck_wallet_settings_on_needs_limits",
                "NOT is_enabled OR num_nulls(min_charge, max_charge, max_balance) = 0");

            // Charging online goes off with the wallet (§18 *Switching it on*).
            table.HasCheckConstraint("ck_wallet_settings_online_needs_on", "NOT is_online_enabled OR is_enabled");

            // A comparison with an empty limit is null, which a check constraint lets through.
            table.HasCheckConstraint(
                "ck_wallet_settings_limits",
                "min_charge > 0 AND max_charge > 0 AND max_balance > 0 "
                + "AND min_charge <= max_charge AND max_charge <= max_balance");
        });

        // numeric(18,2): exact decimal arithmetic, never float (CLAUDE.md).
        builder.Property(settings => settings.MinCharge).HasPrecision(18, Payment.AmountDecimals);
        builder.Property(settings => settings.MaxCharge).HasPrecision(18, Payment.AmountDecimals);
        builder.Property(settings => settings.MaxBalance).HasPrecision(18, Payment.AmountDecimals);

        builder.Property(settings => settings.Version).IsRowVersion();

        // An anonymous object, because every setter on the entity is private (the same as the price
        // list). Off and empty: the limits are the gym's own numbers.
        builder.HasData(new
        {
            Id = WalletSettings.TheId,
            CreatedAt = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero),
            IsEnabled = false,
            IsOnlineEnabled = false,
        });
    }
}
