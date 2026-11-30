using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Errors.Media;
using FluentValidation;

namespace Ekip.Application.Features.Media.Commands.ModerateMediaByAdmin;

public sealed class ModerateMediaByAdminCommandValidator : AbstractValidator<ModerateMediaByAdminCommand>
{
    public ModerateMediaByAdminCommandValidator()
    {
        RuleFor(x => x.ActorAdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.ActorIpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);

        RuleFor(x => x.MediaAssetId)
            .NotEmpty()
            .WithError(MediaErrors.InvalidMediaAssetId);

        RuleFor(x => x.Reason)
            .MaximumLength(1000)
            .WithError(AdminErrors.InvalidReason)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}