using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Commands.ApplyToEkip;

public sealed class ApplyToEkipCommandValidator : AbstractValidator<ApplyToEkipCommand>
{
    public ApplyToEkipCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidIdempotencyKey);

        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidEkipId);

        RuleFor(x => x.ApplicantId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidApplicantId);

        RuleFor(x => x.IntroNote)
            .NotEmpty().WithError(EkipApplicationErrors.InvalidIntroNote)
            .Length(5, 500).WithError(EkipApplicationErrors.InvalidIntroNote);

        RuleFor(x => x.JoinType)
            .IsInEnum()
            .WithError(EkipApplicationErrors.CriteriaJoinTypeNotAllowed);

        RuleForEach(x => x.CompanionUserIds)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidCompanionId);
    }
}