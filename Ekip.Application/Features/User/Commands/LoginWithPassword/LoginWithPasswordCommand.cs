using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.LoginWithPassword;

public sealed record LoginWithPasswordCommand(
    LoginIdentifierType IdentifierType,
    string Identifier,
    string Password,
    string DeviceId,
    DeviceType DeviceType,
    string? DeviceName = null,
    string? AppVersion = null,
    string? FcmPushToken = null,
    string? IpAddress = null) : ICommand<LoginResultDto>;