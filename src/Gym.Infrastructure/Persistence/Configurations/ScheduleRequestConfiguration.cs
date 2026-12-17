using Gym.Application.Coaching;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>schedule_requests</c> table: the programs students picked themselves, for their trainer
/// to confirm, and the answer (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d).
/// </summary>
public sealed class ScheduleRequestConfiguration : IEntityTypeConfiguration<ScheduleRequest>
{
    public void Configure(EntityTypeBuilder<ScheduleRequest> builder)
    {
        builder.ToTable("schedule_requests", table =>
        {
            table.HasCheckConstraint(
                "ck_schedule_requests_status",
                "status IN ('Waiting', 'Accepted', 'Declined', 'Cancelled', 'Replaced', 'Superseded', 'PermissionStopped', 'LinkEnded')");

            // Only the trainer's answer has a day, and it has one always.
            table.HasCheckConstraint(
                "ck_schedule_requests_answered_on_with_answer",
                "(answered_on IS NOT NULL) = (status IN ('Accepted', 'Declined'))");
            table.HasCheckConstraint(
                "ck_schedule_requests_answered_on_not_before_requested_on",
                "answered_on IS NULL OR answered_on >= requested_on");
        });

        builder.Property(request => request.Status).HasConversion<string>().HasMaxLength(20);

        // Links are ended, never deleted, and a pick is history.
        builder.HasOne<TrainerLink>().WithMany().HasForeignKey(request => request.LinkId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Trainer>().WithMany().HasForeignKey(request => request.TrainerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Member>().WithMany().HasForeignKey(request => request.MemberId).OnDelete(DeleteBehavior.Restrict);

        // One pick waiting per link. Named, because the foreign key's own index is on the same column
        // and EF Core would merge two unnamed ones.
        builder.HasIndex(request => request.LinkId, "OneWaitingSchedulePick")
            .IsUnique()
            .HasFilter("status = 'Waiting'")
            .HasDatabaseName(CoachingConstraints.OneWaitingSchedulePick);

        // «سانس‌های من» reads the link's latest pick, whatever became of it.
        builder.HasIndex(request => new { request.LinkId, request.CreatedAt });

        // «درخواست‌ها» lists the trainer's waiting ones.
        builder.HasIndex(request => new { request.TrainerId, request.Status });

        builder.HasMany(request => request.Slots).WithOne().HasForeignKey(slot => slot.RequestId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(request => request.Slots).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(request => request.Version).IsRowVersion();
    }
}
