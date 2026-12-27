using Gym.Application.Announcements;
using Gym.Domain.Announcements;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>The <c>seen_announcements</c> table: which member has seen which announcement (BUSINESS_RULES.md §19).</summary>
public sealed class SeenAnnouncementConfiguration : IEntityTypeConfiguration<SeenAnnouncement>
{
    public void Configure(EntityTypeBuilder<SeenAnnouncement> builder)
    {
        builder.ToTable("seen_announcements");

        builder.HasOne<Announcement>().WithMany().HasForeignKey(seen => seen.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Member>().WithMany().HasForeignKey(seen => seen.MemberId).OnDelete(DeleteBehavior.Restrict);

        // Counted once per member; the Owner's list counts an announcement's rows by it.
        builder.HasIndex(seen => new { seen.AnnouncementId, seen.MemberId })
            .IsUnique()
            .HasDatabaseName(AnnouncementConstraints.SeenOncePerMember);
    }
}
