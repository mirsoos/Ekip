using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.DeactivateAdminAccount;

public sealed class DeactivateAdminAccountCommandValidator : AbstractValidator<DeactivateAdminAccountCommand>
{
    public DeactivateAdminAccountCommandValidator()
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

        RuleFor(x => x.Reason)
            .MaximumLength(1000)
            .WithError(AdminErrors.InvalidReason)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}