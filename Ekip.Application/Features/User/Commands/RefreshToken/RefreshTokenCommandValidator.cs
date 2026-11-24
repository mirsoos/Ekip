using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.RefreshToken;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AuthErrors.InvalidRefreshToken);

        RuleFor(x => x.IpAddress)
            .MaximumLength(64)
            .WithError(AuthErrors.InvalidIpAddress)
            .When(x => !string.IsNullOrWhiteSpace(x.IpAddress));
    }
}