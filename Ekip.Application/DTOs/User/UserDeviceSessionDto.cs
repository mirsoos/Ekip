using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;

public sealed record UserDeviceSessionDto(
    Guid SessionId,
    string DeviceId,
    DeviceType DeviceType,
    string? DeviceName,
    string? AppVersion,
    string? IpAddress,
    DateTime LastActiveAtUtc,
    DateTime ExpiresAtUtc,
    DateTime CreatedAtUtc);