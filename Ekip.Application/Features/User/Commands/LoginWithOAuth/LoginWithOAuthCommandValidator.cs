using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.LoginWithOAuth;

public sealed class LoginWithOAuthCommandValidator : AbstractValidator<LoginWithOAuthCommand>
{
    public LoginWithOAuthCommandValidator()
    {
        RuleFor(x => x.Provider)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOAuthProvider);

        RuleFor(x => x.IdToken)
            .NotEmpty()
            .MaximumLength(8192)
            .WithError(AuthErrors.InvalidOAuthIdToken);

        RuleFor(x => x.DeviceId)
            .NotEmpty()
            .MaximumLength(128)
            .WithError(AuthErrors.InvalidDeviceId);

        RuleFor(x => x.DeviceType)
            .IsInEnum()
            .WithError(AuthErrors.InvalidDeviceType);

        RuleFor(x => x.DeviceName)
            .MaximumLength(150)
            .WithError(AuthErrors.InvalidDeviceName)
            .When(x => !string.IsNullOrWhiteSpace(x.DeviceName));

        RuleFor(x => x.AppVersion)
            .MaximumLength(30)
            .WithError(AuthErrors.InvalidAppVersion)
            .When(x => !string.IsNullOrWhiteSpace(x.AppVersion));

        RuleFor(x => x.FcmPushToken)
            .MaximumLength(512)
            .WithError(AuthErrors.InvalidPushToken)
            .When(x => !string.IsNullOrWhiteSpace(x.FcmPushToken));

        RuleFor(x => x.IpAddress)
            .MaximumLength(64)
            .WithError(AuthErrors.InvalidIpAddress)
            .When(x => !string.IsNullOrWhiteSpace(x.IpAddress));
    }
}