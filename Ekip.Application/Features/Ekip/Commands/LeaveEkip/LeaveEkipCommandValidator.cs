using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.LeaveEkip;

public sealed class LeaveEkipCommandValidator : AbstractValidator<LeaveEkipCommand>
{
    public LeaveEkipCommandValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);
    }
}