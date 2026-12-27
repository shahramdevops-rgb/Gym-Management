using Gym.Domain.Announcements;
using Gym.Domain.Common;
using Gym.Domain.Discounts;

namespace Gym.Domain.Tests.Announcements;

/// <summary>BUSINESS_RULES.md §19, roadmap 17.9.</summary>
public sealed class AnnouncementTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reza = Guid.CreateVersion7();
    private static readonly Guid Sara = Guid.CreateVersion7();

    [Fact]
    public void Create_ATitleAndAText_KeepsThemTrimmedWithOneKindOfLineBreak()
    {
        var announcement = Create(title: "  تخفیف یلدا ", text: "\r\nسلام\r\nتا جمعه\n ").Value;

        announcement.Title.ShouldBe("تخفیف یلدا");
        announcement.Text.ShouldBe("سلام\nتا جمعه");
        announcement.IsShownOn(Today).ShouldBeTrue();
    }

    [Theory]
    [InlineData("  ", "متن", "Announcements.TitleRequired")]
    [InlineData("عنوان", " \n ", "Announcements.TextRequired")]
    public void Create_WithoutWords_IsRefused(string title, string text, string error) =>
        Create(title: title, text: text).Error.Code.ShouldBe(error);

    [Fact]
    public void Create_TooManyCharacters_IsRefusedPastTheLimit()
    {
        Create(title: new string('ا', Announcement.TitleMaxLength)).IsSuccess.ShouldBeTrue();
        Create(title: new string('ا', Announcement.TitleMaxLength + 1)).Error.ShouldBe(AnnouncementErrors.TitleTooLong);
        Create(text: new string('ا', Announcement.TextMaxLength)).IsSuccess.ShouldBeTrue();
        Create(text: new string('ا', Announcement.TextMaxLength + 1)).Error.ShouldBe(AnnouncementErrors.TextTooLong);
    }

    [Fact]
    public void Create_EachGroup_KeepsOnlyWhatItNeeds()
    {
        var everyone = Create(AnnouncementAudience.ActiveMembers, endedWithinDays: 90, memberId: Reza).Value;
        everyone.EndedWithinDays.ShouldBeNull();
        everyone.MemberId.ShouldBeNull();

        var ended = Create(AnnouncementAudience.PlanEnded, endedWithinDays: 90, memberId: Reza).Value;
        ended.EndedWithinDays.ShouldBe(90);
        ended.MemberId.ShouldBeNull();

        var one = Create(AnnouncementAudience.OneMember, endedWithinDays: 90, memberId: Reza).Value;
        one.EndedWithinDays.ShouldBeNull();
        one.MemberId.ShouldBe(Reza);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3650, true)]
    [InlineData(3651, false)]
    public void Create_ForThosePlanEnded_NeedsHowLongAgo(int? days, bool isValid)
    {
        var created = Create(AnnouncementAudience.PlanEnded, endedWithinDays: days);

        created.IsSuccess.ShouldBe(isValid);
        if (!isValid)
        {
            created.Error.ShouldBe(AnnouncementErrors.EndedWithinDaysInvalid);
        }
    }

    [Fact]
    public void Create_ForNobodyInParticular_IsRefused()
    {
        Create(AnnouncementAudience.OneMember).Error.ShouldBe(AnnouncementErrors.MemberRequired);
        Create((AnnouncementAudience)9).Error.ShouldBe(AnnouncementErrors.AudienceInvalid);
        Create(default(AnnouncementAudience)).Error.ShouldBe(AnnouncementErrors.AudienceInvalid);
    }

    [Fact]
    public void Create_ALastDay_MayBeTodayAndNotBefore()
    {
        Create(lastDay: Today).IsSuccess.ShouldBeTrue();
        Create(lastDay: Today.AddDays(-1)).Error.ShouldBe(AnnouncementErrors.LastDayInPast);
    }

    [Fact]
    public void Create_WithACode_IsShownNoLongerThanTheCodeWorks()
    {
        var code = Code(lastDay: Today.AddDays(5));

        Create(lastDay: Today.AddDays(5), code: code).Value.DiscountCodeId.ShouldBe(code.Id);
        Create(lastDay: Today.AddDays(6), code: code).Error.ShouldBe(AnnouncementErrors.LastDayAfterCode);
    }

    [Fact]
    public void Create_WithACodeThatDoesNotWork_IsRefused()
    {
        var stopped = Code();
        stopped.Stop(Now);
        Create(code: stopped).Error.ShouldBe(DiscountErrors.Stopped);

        var over = Code(lastDay: Today.AddDays(-1), madeOn: Today.AddDays(-9));
        Create(lastDay: Today, code: over).Error.ShouldBe(DiscountErrors.Expired);
    }

    [Fact]
    public void Create_WithOneMembersCode_IsForThatMemberOnly()
    {
        var rezas = Code(memberId: Reza);

        Create(AnnouncementAudience.OneMember, memberId: Reza, code: rezas).IsSuccess.ShouldBeTrue();
        Create(AnnouncementAudience.OneMember, memberId: Sara, code: rezas).Error.ShouldBe(AnnouncementErrors.CodeIsOneMembers);
        Create(AnnouncementAudience.ActiveMembers, memberId: Reza, code: rezas).Error.ShouldBe(AnnouncementErrors.CodeIsOneMembers);
    }

    [Fact]
    public void IsShownOn_LastDayIn_AndNotOnceTakenBack()
    {
        var announcement = Create(lastDay: Today.AddDays(2)).Value;

        announcement.IsShownOn(Today.AddDays(2)).ShouldBeTrue();
        announcement.IsShownOn(Today.AddDays(3)).ShouldBeFalse();

        announcement.TakeBack(Now);
        announcement.TakeBack(Now.AddHours(1));

        announcement.IsShownOn(Today).ShouldBeFalse();
        announcement.TakenBackAt.ShouldBe(Now);
    }

    [Fact]
    public void IsFor_EveryActiveMember_LeavesOutASiteUser()
    {
        var announcement = Create(AnnouncementAudience.ActiveMembers).Value;

        announcement.IsFor(Recipient(Reza), Today).ShouldBeTrue();
        announcement.IsFor(Recipient(Reza) with { IsGymMember = false }, Today).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(91, false)]
    public void IsFor_ThosePlanEnded_CountsTheDaysSince(int? daysAgo, bool isFor)
    {
        var announcement = Create(AnnouncementAudience.PlanEnded, endedWithinDays: 90).Value;
        DateOnly? overSince = daysAgo is { } days ? Today.AddDays(-days) : null;

        announcement.IsFor(Recipient(Reza) with { PlansOverSince = overSince }, Today).ShouldBe(isFor);
    }

    [Fact]
    public void IsFor_OneMember_IsNobodyElses()
    {
        var announcement = Create(AnnouncementAudience.OneMember, memberId: Reza).Value;

        announcement.IsFor(Recipient(Reza), Today).ShouldBeTrue();
        announcement.IsFor(Recipient(Sara), Today).ShouldBeFalse();
    }

    private static AnnouncementRecipient Recipient(Guid memberId) => new(memberId, IsGymMember: true, PlansOverSince: null);

    private static DiscountCode Code(DateOnly? lastDay = null, Guid? memberId = null, DateOnly? madeOn = null) =>
        DiscountCode.Create(
            "YALDA", DiscountKind.Percent, 20m, lastDay ?? Today.AddDays(30), maxUses: null, memberId, madeOn ?? Today).Value;

    private static Result<Announcement> Create(
        AnnouncementAudience audience = AnnouncementAudience.ActiveMembers,
        int? endedWithinDays = null,
        Guid? memberId = null,
        DateOnly? lastDay = null,
        DiscountCode? code = null,
        string title = "تخفیف یلدا",
        string text = "تا جمعه") =>
        Announcement.Create(title, text, audience, endedWithinDays, memberId, lastDay ?? Today.AddDays(7), code, Today);
}
