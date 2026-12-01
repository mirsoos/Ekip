using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;
public sealed record DeviceLoginContext(
    string DeviceId,
    DeviceType DeviceType,
    string? DeviceName = null,
    string? AppVersion = null,
    string? FcmPushToken = null,
    string? IpAddress = null);