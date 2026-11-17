using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Commands.ApproveEkipApplication;

public sealed class ApproveEkipApplicationCommandValidator : AbstractValidator<ApproveEkipApplicationCommand>
{
    public ApproveEkipApplicationCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidIdempotencyKey);

        RuleFor(x => x.ApplicationId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidApplicationId);

        RuleFor(x => x.HostUserId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidHostUserId);
    }
}