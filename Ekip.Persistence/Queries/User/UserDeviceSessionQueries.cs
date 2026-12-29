using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Persistence.Queries.User;

internal sealed class UserDeviceSessionQueries(ISqlConnectionFactory connectionFactory)
    : IUserDeviceSessionQueries
{
    private const string FirstPageSql = """
        SELECT
            id AS SessionId,
            device_id AS DeviceId,
            device_type AS DeviceType,
            device_name AS DeviceName,
            app_version AS AppVersion,
            ip_address AS IpAddress,
            last_active_at_utc AS LastActiveAtUtc,
            expires_at_utc AS ExpiresAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM user_device_session
        WHERE user_id = @UserId
          AND is_revoked = FALSE
          AND expires_at_utc > @UtcNow
        ORDER BY last_active_at_utc DESC, id DESC
        LIMIT @FetchLimit;
        """;

    private const string NextPageSql = """
        SELECT
            id AS SessionId,
            device_id AS DeviceId,
            device_type AS DeviceType,
            device_name AS DeviceName,
            app_version AS AppVersion,
            ip_address AS IpAddress,
            last_active_at_utc AS LastActiveAtUtc,
            expires_at_utc AS ExpiresAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM user_device_session
        WHERE user_id = @UserId
          AND is_revoked = FALSE
          AND expires_at_utc > @UtcNow
          AND (last_active_at_utc, id) < (@CursorLastActiveAtUtc, @CursorId)
        ORDER BY last_active_at_utc DESC, id DESC
        LIMIT @FetchLimit;
        """;

    public async Task<CursorPagedResult<UserDeviceSessionDto>> GetUserActiveSessionsAsync(
        Guid userId,
        DateTime utcNow,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<UserSessionCursor>(cursor, out var cursorValue))
            return CursorPagedResult<UserDeviceSessionDto>.Empty;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var fetchLimit = pageSize + 1;
        var sql = cursorValue.HasValue ? NextPageSql : FirstPageSql;

        var cursorTimestamp = cursorValue.HasValue
            ? DateTime.SpecifyKind(cursorValue.Value.LastActiveAtUtc, DateTimeKind.Utc)
            : DateTime.MinValue;

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                UtcNow = utcNow,
                CursorLastActiveAtUtc = cursorTimestamp,
                CursorId = cursorValue?.Id ?? Guid.Empty,
                FetchLimit = fetchLimit
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<UserDeviceSessionRow>(command);

        var items = rows
            .Select(r => new UserDeviceSessionDto(
                r.SessionId,
                r.DeviceId,
                (DeviceType)r.DeviceType,
                r.DeviceName,
                r.AppVersion,
                r.IpAddress,
                r.LastActiveAtUtc,
                r.ExpiresAtUtc,
                r.CreatedAtUtc))
            .ToList();

        return CursorPagedResult<UserDeviceSessionDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new UserSessionCursor(item.LastActiveAtUtc, item.SessionId)));
    }

    private const string GetActivePushTokensSql = """
        SELECT DISTINCT fcm_push_token
        FROM user_device_session
        WHERE user_id = @UserId
          AND is_revoked = FALSE
          AND expires_at_utc > @UtcNow
          AND fcm_push_token IS NOT NULL
          AND fcm_push_token <> '';
        """;

    public async Task<IReadOnlyList<string>> GetActivePushTokensAsync(
        Guid userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var tokens = await connection.QueryAsync<string>(new CommandDefinition(
            GetActivePushTokensSql,
            new { UserId = userId, UtcNow = utcNow },
            cancellationToken: cancellationToken));

        return tokens.AsList();
    }

    private sealed class UserDeviceSessionRow
    {
        public Guid SessionId { get; init; }
        public string DeviceId { get; init; } = null!;
        public int DeviceType { get; init; }
        public string? DeviceName { get; init; }
        public string? AppVersion { get; init; }
        public string? IpAddress { get; init; }
        public DateTime LastActiveAtUtc { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}