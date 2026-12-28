using Gym.Domain.Notifications;

namespace Gym.Domain.Tests.Notifications;

/// <summary>Who a broadcast goes to (BUSINESS_RULES.md §10 <i>The broadcast</i>, tasks 10.13 and 17.10).</summary>
public sealed class BroadcastGroupTests
{
    private static readonly Guid Reza = Guid.CreateVersion7();

    [Theory]
    [InlineData(BroadcastAudience.ActiveMembers, null, false)]
    [InlineData(BroadcastAudience.MembersWithUsablePlan, null, false)]
    [InlineData(BroadcastAudience.PlanEnded, 90, false)]
    [InlineData(BroadcastAudience.OneMember, null, true)]
    public void Create_EachGroup_KeepsOnlyWhatItNeeds(BroadcastAudience audience, int? keptDays, bool keepsMember)
    {
        var group = BroadcastGroup.Create(audience, endedWithinDays: 90, memberId: Reza).Value;

        (group.Audience, group.EndedWithinDays, group.MemberId).ShouldBe((audience, keptDays, keepsMember ? Reza : null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(3651)]
    public void Create_PlanEndedWithoutAUsefulNumberOfDays_IsRefused(int? days) =>
        BroadcastGroup.Create(BroadcastAudience.PlanEnded, days).Error.ShouldBe(SmsBroadcastErrors.EndedWithinDaysInvalid);

    [Fact]
    public void Create_OneMemberWithoutTheMember_IsRefused() =>
        BroadcastGroup.Create(BroadcastAudience.OneMember, 90).Error.ShouldBe(SmsBroadcastErrors.MemberRequired);

    [Fact]
    public void Create_UnknownAudience_IsRefused() =>
        BroadcastGroup.Create((BroadcastAudience)99).Error.ShouldBe(SmsBroadcastErrors.UnknownAudience);
}
