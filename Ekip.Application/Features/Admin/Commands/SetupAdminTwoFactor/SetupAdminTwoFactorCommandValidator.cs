using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.SetupAdminTwoFactor;

public sealed class SetupAdminTwoFactorCommandValidator : AbstractValidator<SetupAdminTwoFactorCommand>
{
    public SetupAdminTwoFactorCommandValidator()
    {
        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);
    }
}