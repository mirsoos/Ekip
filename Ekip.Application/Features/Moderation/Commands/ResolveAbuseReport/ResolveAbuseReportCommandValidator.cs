using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Moderation;
using Ekip.Domain.Errors.Moderation;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Moderation.Commands.ResolveAbuseReport;

public sealed class ResolveAbuseReportCommandValidator : AbstractValidator<ResolveAbuseReportCommand>
{
    public ResolveAbuseReportCommandValidator()
    {
        RuleFor(x => x.ReportId)
            .NotEmpty()
            .WithError(ModerationErrors.InvalidReportId);

        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.AdminNote)
            .NotEmpty()
            .MinimumLength(3)
            .MaximumLength(AbuseReport.MaxAdminNoteLength)
            .WithError(ModerationErrors.InvalidAdminNote);
    }
}