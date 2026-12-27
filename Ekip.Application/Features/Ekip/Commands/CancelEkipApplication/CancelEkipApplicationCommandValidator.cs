using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Commands.CancelEkipApplication;

public sealed class CancelEkipApplicationCommandValidator : AbstractValidator<CancelEkipApplicationCommand>
{
    public CancelEkipApplicationCommandValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidApplicationId);

        RuleFor(x => x.ApplicantUserId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidApplicantId);
    }
}