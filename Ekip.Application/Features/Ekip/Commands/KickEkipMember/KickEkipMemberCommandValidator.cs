using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.KickEkipMember;

public sealed class KickEkipMemberCommandValidator : AbstractValidator<KickEkipMemberCommand>
{
    public KickEkipMemberCommandValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.HostUserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithError(EkipErrors.KickReasonRequired)
            .MaximumLength(500)
            .WithError(EkipErrors.KickReasonRequired);
    }
}