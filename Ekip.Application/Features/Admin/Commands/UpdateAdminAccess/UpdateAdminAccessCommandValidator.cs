using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.UpdateAdminAccess;

public sealed class UpdateAdminAccessCommandValidator : AbstractValidator<UpdateAdminAccessCommand>
{
    public UpdateAdminAccessCommandValidator()
    {
        RuleFor(x => x.ActorAdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.TargetAdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.ActorIpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);

        RuleFor(x => x.Role)
            .IsInEnum()
            .WithError(AdminErrors.InvalidRole);

        RuleFor(x => x.Reason)
            .MaximumLength(1000)
            .WithError(AdminErrors.InvalidReason)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}