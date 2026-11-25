using System.Text;
using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Admin;
using Ekip.Domain.Enums.Admin;

namespace Ekip.Persistence.Queries.Admin;

internal sealed class AdminQueries(ISqlConnectionFactory connectionFactory) : IAdminQueries
{
    private const string GetAdminByIdSql = """
        SELECT
            id AS AdminId,
            user_name AS UserName,
            email AS Email,
            first_name AS FirstName,
            last_name AS LastName,
            role AS Role,
            is_two_factor_activated AS IsTwoFactorActivated,
            is_active AS IsActive,
            last_login_at_utc AS LastLoginAtUtc,
            allowed_ips AS AllowedIps,
            permissions AS Permissions,
            created_at_utc AS CreatedAtUtc
        FROM admin_account
        WHERE id = @AdminId
          AND is_deleted = FALSE
        LIMIT 1;
        """;

    private const string AuditLogsSelectPrefix = """
        SELECT
            l.id AS Id,
            l.admin_id AS AdminId,
            a.user_name AS AdminUserName,
            l.action_type AS ActionType,
            l.target_entity AS TargetEntity,
            l.target_id AS TargetId,
            l.old_value_json AS OldValueJson,
            l.new_value_json AS NewValueJson,
            l.reason AS Reason,
            l.admin_ip_address AS AdminIpAddress,
            l.created_at_utc AS CreatedAtUtc
        FROM admin_audit_log l
        INNER JOIN admin_account a ON a.id = l.admin_id
        """;

    public async Task<AdminAccountDto?> GetAdminByIdAsync(
        Guid adminId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetAdminByIdSql,
            new { AdminId = adminId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<AdminAccountRow>(command);
        if (row is null)
            return null;

        return new AdminAccountDto(
            row.AdminId,
            row.UserName,
            row.Email,
            row.FirstName,
            row.LastName,
            (AdminRole)row.Role,
            row.IsTwoFactorActivated,
            row.IsActive,
            row.LastLoginAtUtc,
            row.AllowedIps ?? [],
            row.Permissions ?? [],
            row.CreatedAtUtc);
    }

    public async Task<CursorPagedResult<AdminAuditLogItemDto>> GetAuditLogsAsync(
        Guid? adminId,
        AdminActionType? actionType,
        string? targetEntity,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<AdminAuditLogItemDto>.Empty;

        var conditions = new List<string>(4);
        var parameters = new DynamicParameters();
        parameters.Add("FetchLimit", pageSize + 1);

        if (adminId.HasValue)
        {
            conditions.Add("l.admin_id = @AdminId");
            parameters.Add("AdminId", adminId.Value);
        }

        if (actionType.HasValue)
        {
            conditions.Add("l.action_type = @ActionType");
            parameters.Add("ActionType", (int)actionType.Value);
        }

        if (!string.IsNullOrWhiteSpace(targetEntity))
        {
            conditions.Add("l.target_entity = @TargetEntity");
            parameters.Add("TargetEntity", targetEntity.Trim());
        }

        if (cursorId.HasValue)
        {
            conditions.Add("l.id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        var sqlBuilder = new StringBuilder(AuditLogsSelectPrefix);
        if (conditions.Count > 0)
        {
            sqlBuilder.Append("\nWHERE ");
            sqlBuilder.Append(string.Join("\n  AND ", conditions));
        }

        sqlBuilder.Append("\nORDER BY l.id DESC\nLIMIT @FetchLimit;");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<AdminAuditLogRow>(command);
        var items = rows.Select(r => new AdminAuditLogItemDto(
            r.Id,
            r.AdminId,
            r.AdminUserName,
            (AdminActionType)r.ActionType,
            r.TargetEntity,
            r.TargetId,
            r.OldValueJson,
            r.NewValueJson,
            r.Reason,
            r.AdminIpAddress,
            r.CreatedAtUtc)).ToList();

        return CursorPagedResult<AdminAuditLogItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    private sealed class AdminAccountRow
    {
        public Guid AdminId { get; init; }
        public string UserName { get; init; } = null!;
        public string Email { get; init; } = null!;
        public string FirstName { get; init; } = null!;
        public string LastName { get; init; } = null!;
        public int Role { get; init; }
        public bool IsTwoFactorActivated { get; init; }
        public bool IsActive { get; init; }
        public DateTime? LastLoginAtUtc { get; init; }
        public string[]? AllowedIps { get; init; }
        public string[]? Permissions { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class AdminAuditLogRow
    {
        public Guid Id { get; init; }
        public Guid AdminId { get; init; }
        public string AdminUserName { get; init; } = null!;
        public int ActionType { get; init; }
        public string TargetEntity { get; init; } = null!;
        public Guid TargetId { get; init; }
        public string? OldValueJson { get; init; }
        public string NewValueJson { get; init; } = null!;
        public string? Reason { get; init; }
        public string AdminIpAddress { get; init; } = null!;
        public DateTime CreatedAtUtc { get; init; }
    }
}