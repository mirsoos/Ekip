using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Commands.RejectEkipApplication;

public sealed class RejectEkipApplicationCommandValidator : AbstractValidator<RejectEkipApplicationCommand>
{
    public RejectEkipApplicationCommandValidator()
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

        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason))
            .WithError(EkipApplicationErrors.InvalidRejectionReason);
    }
}