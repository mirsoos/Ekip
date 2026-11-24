using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.LoginWithPassword;

public sealed class LoginWithPasswordCommandValidator : AbstractValidator<LoginWithPasswordCommand>
{
    public LoginWithPasswordCommandValidator()
    {
        RuleFor(x => x.IdentifierType)
            .IsInEnum()
            .WithError(AuthErrors.InvalidIdentifierType);

        RuleFor(x => x.Identifier)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AuthErrors.InvalidIdentifier);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MaximumLength(128)
            .WithError(UserErrors.InvalidPassword);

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