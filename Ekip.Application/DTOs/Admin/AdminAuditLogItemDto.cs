using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.DTOs.Admin;
public sealed record AdminAuditLogItemDto(
    Guid Id,
    Guid AdminId,
    string AdminUserName,
    AdminActionType ActionType,
    string TargetEntity,
    Guid TargetId,
    string? OldValueJson,
    string NewValueJson,
    string? Reason,
    string AdminIpAddress,
    DateTime CreatedAtUtc);