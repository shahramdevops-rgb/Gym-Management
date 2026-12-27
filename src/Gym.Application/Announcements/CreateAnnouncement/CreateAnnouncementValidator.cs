using FluentValidation;

using Gym.Domain.Announcements;

namespace Gym.Application.Announcements.CreateAnnouncement;

/// <summary>
/// The limits <see cref="Announcement.Create"/> enforces that need nothing but the form, checked first so
/// the form hears about each field.
/// </summary>
public sealed class CreateAnnouncementValidator : AbstractValidator<CreateAnnouncementCommand>
{
    public CreateAnnouncementValidator()
    {
        RuleFor(command => command.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithErrorCode(AnnouncementErrors.TitleRequired.Code)
            .WithMessage(AnnouncementErrors.TitleRequired.Description)
            .Must(title => Announcement.NormalizeTitle(title).Length <= Announcement.TitleMaxLength)
            .WithErrorCode(AnnouncementErrors.TitleTooLong.Code)
            .WithMessage(AnnouncementErrors.TitleTooLong.Description);

        RuleFor(command => command.Text)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithErrorCode(AnnouncementErrors.TextRequired.Code)
            .WithMessage(AnnouncementErrors.TextRequired.Description)
            .Must(text => Announcement.NormalizeText(text).Length <= Announcement.TextMaxLength)
            .WithErrorCode(AnnouncementErrors.TextTooLong.Code)
            .WithMessage(AnnouncementErrors.TextTooLong.Description);

        RuleFor(command => command.Audience)
            .IsInEnum()
            .WithErrorCode(AnnouncementErrors.AudienceInvalid.Code)
            .WithMessage(AnnouncementErrors.AudienceInvalid.Description);

        RuleFor(command => command.EndedWithinDays)
            .Must(days => days is >= Announcement.MinEndedWithinDays and <= Announcement.MaxEndedWithinDays)
            .When(command => command.Audience == AnnouncementAudience.PlanEnded)
            .WithErrorCode(AnnouncementErrors.EndedWithinDaysInvalid.Code)
            .WithMessage(AnnouncementErrors.EndedWithinDaysInvalid.Description);

        RuleFor(command => command.MemberId)
            .NotNull()
            .When(command => command.Audience == AnnouncementAudience.OneMember)
            .WithErrorCode(AnnouncementErrors.MemberRequired.Code)
            .WithMessage(AnnouncementErrors.MemberRequired.Description);
    }
}
