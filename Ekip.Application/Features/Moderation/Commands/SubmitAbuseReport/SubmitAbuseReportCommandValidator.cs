using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Moderation;
using Ekip.Domain.Enums.Moderation;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Moderation;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Moderation.Commands.SubmitAbuseReport;

public sealed class SubmitAbuseReportCommandValidator : AbstractValidator<SubmitAbuseReportCommand>
{
    public SubmitAbuseReportCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipErrors.InvalidIdempotencyKey);

        RuleFor(x => x.ReporterId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.TargetId)
            .NotEmpty()
            .WithError(ModerationErrors.InvalidTargetId);

        RuleFor(x => x.TargetType)
            .IsInEnum()
            .WithError(ModerationErrors.InvalidTargetType);

        RuleFor(x => x.Reason)
            .IsInEnum()
            .WithError(ModerationErrors.InvalidReasonCategory);

        RuleFor(x => x)
            .Must(x => x.TargetType != ReportTargetType.UserProfile || x.ReporterId != x.TargetId)
            .WithError(ModerationErrors.CannotReportSelf);

        RuleFor(x => x.Description)
            .MaximumLength(AbuseReport.MaxDescriptionLength)
            .WithError(ModerationErrors.InvalidDescription)
            .When(x => !string.IsNullOrEmpty(x.Description));

        When(x => x.EvidenceMediaAssetIds is not null, () =>
        {
            RuleFor(x => x.EvidenceMediaAssetIds!)
                .Must(list => list.All(id => id != Guid.Empty))
                .WithError(ModerationErrors.InvalidEvidenceAssetId)
                .Must(list => list.Distinct().Count() <= AbuseReport.MaxEvidenceAssetsCount)
                .WithError(ModerationErrors.TooManyEvidenceAssets);
        });
    }
}