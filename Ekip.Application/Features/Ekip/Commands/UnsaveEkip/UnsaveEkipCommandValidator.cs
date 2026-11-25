using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.UnsaveEkip;

public sealed class UnsaveEkipCommandValidator : AbstractValidator<UnsaveEkipCommand>
{
    public UnsaveEkipCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);
    }
}