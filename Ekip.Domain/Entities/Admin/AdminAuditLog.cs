using Ekip.Domain.Base;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Admin;

public class AdminAuditLog : BaseEntity, IAggregateRoot, ICreatedAuditable, IAppendOnlyEntity
{
    public Guid AdminId { get; private set; }
    public AdminActionType ActionType { get; private set; }
    public string TargetEntity { get; private set; }
    public Guid TargetId { get; private set; }
    public string? OldValueJson { get; private set; }
    public string NewValueJson { get; private set; }
    public string? Reason { get; private set; }
    public string AdminIpAddress { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private AdminAuditLog()
    {
        TargetEntity = null!;
        NewValueJson = null!;
        AdminIpAddress = null!;
    }

    private AdminAuditLog(
        Guid adminId,
        AdminActionType actionType,
        string targetEntity,
        Guid targetId,
        string? oldValueJson,
        string newValueJson,
        string? reason,
        string adminIpAddress,
        DateTime createdAtUtc)
    {
        AdminId = adminId;
        ActionType = actionType;
        TargetEntity = targetEntity;
        TargetId = targetId;
        OldValueJson = oldValueJson;
        NewValueJson = newValueJson;
        Reason = reason;
        AdminIpAddress = adminIpAddress;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<AdminAuditLog> Create(
        Guid adminId,
        AdminActionType actionType,
        string targetEntity,
        Guid targetId,
        string newValueJson,
        string adminIpAddress,
        DateTime utcNow,
        string? oldValueJson = null,
        string? reason = null)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (!Enum.IsDefined(actionType))
            return AdminErrors.InvalidActionType;

        if (string.IsNullOrWhiteSpace(targetEntity) || targetEntity.Trim().Length > 100)
            return AdminErrors.InvalidTargetEntity;

        if (targetId == Guid.Empty)
            return AdminErrors.InvalidTargetId;

        if (string.IsNullOrWhiteSpace(newValueJson))
            return AdminErrors.InvalidJsonPayload;

        if (string.IsNullOrWhiteSpace(adminIpAddress) || adminIpAddress.Trim().Length > 64)
            return AdminErrors.InvalidIpAddress;

        var normalizedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (normalizedReason is { Length: > 1000 })
            return AdminErrors.InvalidReason;

        var normalizedOldJson = string.IsNullOrWhiteSpace(oldValueJson) ? null : oldValueJson.Trim();

        return new AdminAuditLog(
            adminId,
            actionType,
            targetEntity.Trim(),
            targetId,
            normalizedOldJson,
            newValueJson.Trim(),
            normalizedReason,
            adminIpAddress.Trim(),
            utcNow);
    }
}