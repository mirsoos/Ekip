using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.LoginWithOtp;

public sealed class LoginWithOtpCommandValidator : AbstractValidator<LoginWithOtpCommand>
{
    public LoginWithOtpCommandValidator()
    {
        RuleFor(x => x.Channel)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOtpChannel);

        RuleFor(x => x.Identifier)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AuthErrors.InvalidIdentifier);

        RuleFor(x => x.Code)
            .Must(code => code.IsNumericCode(4, 8))
            .WithError(AuthErrors.InvalidOtpCode);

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