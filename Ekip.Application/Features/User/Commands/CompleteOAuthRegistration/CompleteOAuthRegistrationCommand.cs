using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.CompleteOAuthRegistration;

public sealed record CompleteOAuthRegistrationCommand(
    string RegistrationToken,
    string Username,
    string FirstName,
    string LastName,
    Gender UserGender,
    DateOnly BirthDate,
    string DeviceId,
    DeviceType DeviceType,
    string? PhoneNumber = null,
    Guid? CityId = null,
    string? ReferralCode = null,
    string? DeviceName = null,
    string? AppVersion = null,
    string? FcmPushToken = null,
    string? IpAddress = null,
    string? PhoneVerificationToken = null) : ICommand<AuthTokensDto>;