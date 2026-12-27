using Gym.Domain.Announcements;
using Gym.Domain.Discounts;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>The <c>announcements</c> table (BUSINESS_RULES.md §19).</summary>
public sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.ToTable("announcements", table =>
        {
            table.HasCheckConstraint("ck_announcements_words", "btrim(title) <> '' AND btrim(text) <> ''");

            // Each group keeps what it needs and nothing of the others.
            table.HasCheckConstraint(
                "ck_announcements_audience",
                "audience IN ('ActiveMembers', 'PlanEnded', 'OneMember')"
                + " AND (audience = 'PlanEnded') = (ended_within_days IS NOT NULL)"
                + " AND (audience = 'OneMember') = (member_id IS NOT NULL)");

            table.HasCheckConstraint(
                "ck_announcements_ended_within_days",
                $"ended_within_days BETWEEN {Announcement.MinEndedWithinDays} AND {Announcement.MaxEndedWithinDays}");
        });

        builder.Property(announcement => announcement.Title).HasMaxLength(Announcement.TitleMaxLength).IsRequired();
        builder.Property(announcement => announcement.Text).HasMaxLength(Announcement.TextMaxLength).IsRequired();
        builder.Property(announcement => announcement.Audience).HasConversion<string>().HasMaxLength(20);

        // Restrict: neither a member nor a code is ever deleted.
        builder.HasOne<Member>().WithMany().HasForeignKey(announcement => announcement.MemberId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountCode>().WithMany().HasForeignKey(announcement => announcement.DiscountCodeId).OnDelete(DeleteBehavior.Restrict);

        // What the app asks for each time it is opened: those not over yet.
        builder.HasIndex(announcement => announcement.LastDay).HasFilter("taken_back_at IS NULL");

        builder.Property(announcement => announcement.Version).IsRowVersion();
    }
}
