using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.CancelEkip;

public sealed class CancelEkipCommandValidator : AbstractValidator<CancelEkipCommand>
{
    public CancelEkipCommandValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.ActorUserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithError(EkipErrors.CancellationReasonRequired)
            .MaximumLength(500)
            .WithError(EkipErrors.CancellationReasonRequired);
    }
}