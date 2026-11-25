using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.AdminRefreshToken;

public sealed class AdminRefreshTokenCommandValidator : AbstractValidator<AdminRefreshTokenCommand>
{
    public AdminRefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AdminErrors.InvalidRefreshToken);

        RuleFor(x => x.IpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);
    }
}