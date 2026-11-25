namespace Ekip.Application.DTOs.Configuration;
public sealed record SystemSettingDto(
    Guid Id,
    string Key,
    string ValueJson,
    string Description,
    bool IsPublic,
    Guid CreatedByAdminId,
    Guid? UpdatedByAdminId,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);