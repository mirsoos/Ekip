using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.SaveEkip;

public sealed class SaveEkipCommandValidator : AbstractValidator<SaveEkipCommand>
{
    public SaveEkipCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);
    }
}