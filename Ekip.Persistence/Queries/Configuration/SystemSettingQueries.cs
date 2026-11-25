using System.Text;
using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Configuration;

namespace Ekip.Persistence.Queries.Configuration;

internal sealed class SystemSettingQueries(ISqlConnectionFactory connectionFactory) : ISystemSettingQueries
{
    private const string GetPublicSettingsSql = """
        SELECT
            key AS Key,
            value_json::text AS ValueJson,
            updated_at_utc AS UpdatedAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM system_setting
        WHERE is_public = TRUE
        ORDER BY key ASC;
        """;

    private const string GetPublicSettingByKeySql = """
        SELECT
            key AS Key,
            value_json::text AS ValueJson,
            updated_at_utc AS UpdatedAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM system_setting
        WHERE key = @Key
          AND is_public = TRUE
        LIMIT 1;
        """;

    private const string GetAllSettingsSelectPrefix = """
        SELECT
            id AS Id,
            key AS Key,
            value_json::text AS ValueJson,
            description AS Description,
            is_public AS IsPublic,
            created_by_admin_id AS CreatedByAdminId,
            updated_by_admin_id AS UpdatedByAdminId,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM system_setting
        """;

    public async Task<IReadOnlyList<PublicSettingDto>> GetPublicSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(GetPublicSettingsSql, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<PublicSettingDto>(command);

        return rows.AsList();
    }

    public async Task<PublicSettingDto?> GetPublicSettingByKeyAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = key.Trim().ToLowerInvariant();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetPublicSettingByKeySql,
            new { Key = normalizedKey },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<PublicSettingDto>(command);
    }

    public async Task<CursorPagedResult<SystemSettingDto>> GetAllSettingsAsync(
        string? keyPrefix,
        bool? isPublic,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<SystemSettingDto>.Empty;

        var conditions = new List<string>(3);
        var parameters = new DynamicParameters();
        parameters.Add("FetchLimit", pageSize + 1);

        if (!string.IsNullOrWhiteSpace(keyPrefix))
        {
            var escaped = keyPrefix.Trim().ToLowerInvariant()
                .Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal);

            conditions.Add(@"key LIKE @KeyPrefixPattern ESCAPE '\'");
            parameters.Add("KeyPrefixPattern", $"{escaped}%");
        }

        if (isPublic.HasValue)
        {
            conditions.Add("is_public = @IsPublic");
            parameters.Add("IsPublic", isPublic.Value);
        }

        if (cursorId.HasValue)
        {
            conditions.Add("id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        var sqlBuilder = new StringBuilder(GetAllSettingsSelectPrefix);
        if (conditions.Count > 0)
        {
            sqlBuilder.Append("\nWHERE ");
            sqlBuilder.Append(string.Join("\n  AND ", conditions));
        }

        sqlBuilder.Append("\nORDER BY id DESC\nLIMIT @FetchLimit;");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<SystemSettingDto>(command);
        var items = rows.AsList();

        return CursorPagedResult<SystemSettingDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }
}