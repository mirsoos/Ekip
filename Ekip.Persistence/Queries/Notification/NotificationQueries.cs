using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Notification;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Notification;
using Ekip.Domain.Enums.Notification;

namespace Ekip.Persistence.Queries.Notification;

internal sealed class NotificationQueries(ISqlConnectionFactory connectionFactory) : INotificationQueries
{
    private const string BaseSelectClause = """
        SELECT
            id AS Id,
            recipient_id AS RecipientId,
            actor_id AS ActorId,
            type AS Type,
            title AS Title,
            body AS Body,
            reference_entity_id AS ReferenceEntityId,
            deep_link AS DeepLink,
            is_read AS IsRead,
            read_at_utc AS ReadAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM notification
        WHERE recipient_id = @UserId
        """;

    private const string OrderLimitClause = """

        ORDER BY id DESC
        LIMIT @FetchLimit;
        """;

    private const string AllFirstPageSql =
        BaseSelectClause + OrderLimitClause;

    private const string AllNextPageSql =
        BaseSelectClause + "\n  AND id < @CursorId" + OrderLimitClause;

    private const string UnreadFirstPageSql =
        BaseSelectClause + "\n  AND is_read = FALSE" + OrderLimitClause;

    private const string UnreadNextPageSql =
        BaseSelectClause + "\n  AND is_read = FALSE\n  AND id < @CursorId" + OrderLimitClause;

    private const string UnreadCountSql = """
        SELECT COUNT(*)::int
        FROM notification
        WHERE recipient_id = @UserId
          AND is_read = FALSE;
        """;

    public async Task<CursorPagedResult<NotificationItemDto>> GetUserNotificationsAsync(
        Guid userId,
        bool unreadOnly,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<NotificationItemDto>.Empty;

        var sql = (unreadOnly, cursorId.HasValue) switch
        {
            (false, false) => AllFirstPageSql,
            (false, true) => AllNextPageSql,
            (true, false) => UnreadFirstPageSql,
            (true, true) => UnreadNextPageSql
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<NotificationRow>(command);
        var items = rows.Select(r => new NotificationItemDto(
            r.Id,
            r.RecipientId,
            r.ActorId,
            (NotificationType)r.Type,
            r.Title,
            r.Body,
            r.ReferenceEntityId,
            r.DeepLink,
            r.IsRead,
            r.ReadAtUtc,
            r.CreatedAtUtc)).ToList();

        return CursorPagedResult<NotificationItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    public async Task<int> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            UnreadCountSql,
            new { UserId = userId },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command);
    }

    private sealed class NotificationRow
    {
        public Guid Id { get; init; }
        public Guid RecipientId { get; init; }
        public Guid? ActorId { get; init; }
        public int Type { get; init; }
        public string Title { get; init; } = null!;
        public string Body { get; init; } = null!;
        public Guid? ReferenceEntityId { get; init; }
        public string? DeepLink { get; init; }
        public bool IsRead { get; init; }
        public DateTime? ReadAtUtc { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}