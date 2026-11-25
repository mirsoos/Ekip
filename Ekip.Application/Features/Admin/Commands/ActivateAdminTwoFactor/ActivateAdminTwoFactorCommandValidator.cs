using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.ActivateAdminTwoFactor;

public sealed class ActivateAdminTwoFactorCommandValidator : AbstractValidator<ActivateAdminTwoFactorCommand>
{
    public ActivateAdminTwoFactorCommandValidator()
    {
        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.TotpCode)
            .NotEmpty()
            .Length(6)
            .WithError(AdminErrors.InvalidTotpCode);
    }
}