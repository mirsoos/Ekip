using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.CompleteOAuthRegistration;

public sealed class CompleteOAuthRegistrationCommandValidator
    : AbstractValidator<CompleteOAuthRegistrationCommand>
{
    public CompleteOAuthRegistrationCommandValidator()
    {
        RuleFor(x => x.RegistrationToken)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AuthErrors.OAuthRegistrationTokenInvalidOrExpired);

        RuleFor(x => x.Username)
            .NotEmpty()
            .Length(3, 50)
            .WithError(UserErrors.InvalidUsername);

        RuleFor(x => x.FirstName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(UserErrors.InvalidFirstName);

        RuleFor(x => x.LastName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(UserErrors.InvalidLastName);

        RuleFor(x => x.UserGender)
            .IsInEnum()
            .WithError(UserErrors.InvalidGender);

        RuleFor(x => x.BirthDate)
            .Must(d => d != default)
            .WithError(UserErrors.InvalidBirthDate);

        RuleFor(x => x.CityId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(UserErrors.InvalidCityId);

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