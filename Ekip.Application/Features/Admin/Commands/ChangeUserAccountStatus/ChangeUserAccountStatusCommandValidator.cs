using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.ChangeUserAccountStatus;

public sealed class ChangeUserAccountStatusCommandValidator : AbstractValidator<ChangeUserAccountStatusCommand>
{
    public ChangeUserAccountStatusCommandValidator()
    {
        RuleFor(x => x.ActorAdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.ActorIpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);

        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.NewStatus)
            .IsInEnum()
            .WithError(UserErrors.AccountNotActive);

        RuleFor(x => x.Reason)
            .MaximumLength(1000)
            .WithError(AdminErrors.InvalidReason)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}