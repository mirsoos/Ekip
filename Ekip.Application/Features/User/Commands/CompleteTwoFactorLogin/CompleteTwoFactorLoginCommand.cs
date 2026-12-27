using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.CompleteTwoFactorLogin;

public sealed record CompleteTwoFactorLoginCommand(string ChallengeToken, string Code, string DeviceId)
    : ICommand<AuthTokensDto>;

internal sealed class CompleteTwoFactorLoginCommandValidator : AbstractValidator<CompleteTwoFactorLoginCommand>
{
    public CompleteTwoFactorLoginCommandValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty().MaximumLength(512).WithError(AuthErrors.OtpInvalidOrExpired);
        RuleFor(x => x.DeviceId).NotEmpty().MaximumLength(128).WithError(AuthErrors.InvalidDeviceId);
        RuleFor(x => x.Code).Must(code => code.IsNumericCode(4, 8)).WithError(AuthErrors.InvalidOtpCode);
    }
}
