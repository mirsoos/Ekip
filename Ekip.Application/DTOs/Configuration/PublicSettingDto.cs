namespace Ekip.Application.DTOs.Configuration;
public sealed record PublicSettingDto(
    string Key,
    string ValueJson,
    DateTime? UpdatedAtUtc,
    DateTime CreatedAtUtc);