using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.LoginWithOAuth;

public sealed record LoginWithOAuthCommand(
    OAuthProvider Provider,
    string IdToken,
    string DeviceId,
    DeviceType DeviceType,
    string? DeviceName = null,
    string? AppVersion = null,
    string? FcmPushToken = null,
    string? IpAddress = null) : ICommand<OAuthLoginResultDto>;