using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Commands.ApproveEkipApplication;

public sealed class ApproveEkipApplicationCommandValidator : AbstractValidator<ApproveEkipApplicationCommand>
{
    public ApproveEkipApplicationCommandValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty().WithError(EkipApplicationErrors.ApplicationNotFound);

        RuleFor(x => x.HostUserId)
            .NotEmpty().WithError(EkipApplicationErrors.UnauthorizedHostAction);
    }
}