using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.LoginWithOtp;

public sealed record LoginWithOtpCommand(
    OtpChannel Channel,
    string Identifier,
    string Code,
    string DeviceId,
    DeviceType DeviceType,
    string? DeviceName = null,
    string? AppVersion = null,
    string? FcmPushToken = null,
    string? IpAddress = null) : ICommand<AuthTokensDto>;