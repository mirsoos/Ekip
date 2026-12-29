using System.Text.Json;
using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Messaging;
using Ekip.Domain.Enums.Messaging;

namespace Ekip.Persistence.Queries.Messaging;

internal sealed class MessagingQueries(ISqlConnectionFactory connectionFactory) : IMessagingQueries
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string ConversationsCtePrefix = """
        WITH paged_conversations AS (
            SELECT
                c.id,
                c.conversation_type,
                c.ekip_id,
                c.participant_one_id,
                c.participant_two_id,
                c.theme::text AS theme_json,
                c.last_message_preview,
                c.last_message_at_utc,
                COALESCE(c.last_message_at_utc, c.created_at_utc) AS activity_at_utc,
                cp.unread_count,
                cp.is_muted
            FROM conversation_participant cp
            INNER JOIN conversation c ON c.id = cp.conversation_id
            WHERE cp.user_id = @UserId
              AND cp.is_active = TRUE
              AND c.is_deleted = FALSE
        """;

    private const string ConversationsCteSuffix = """

            ORDER BY activity_at_utc DESC, c.id DESC
            LIMIT @FetchLimit
        )
        SELECT
            pc.id AS Id,
            pc.conversation_type AS ConversationType,
            pc.ekip_id AS EkipId,
            CASE
                WHEN pc.conversation_type = 2 THEN e.title
                WHEN pc.participant_one_id = @UserId THEN COALESCE(NULLIF(TRIM(CONCAT(p2.first_name, ' ', p2.last_name)), ''), u2.username)
                ELSE COALESCE(NULLIF(TRIM(CONCAT(p1.first_name, ' ', p1.last_name)), ''), u1.username)
            END AS DisplayName,
            CASE
                WHEN pc.conversation_type = 2 THEN e.media_asset_ids[1]
                WHEN pc.participant_one_id = @UserId THEN p2.avatar_asset_id
                ELSE p1.avatar_asset_id
            END AS AvatarAssetId,
            pc.theme_json AS ThemeJson,
            pc.last_message_preview AS LastMessagePreview,
            pc.last_message_at_utc AS LastMessageAtUtc,
            pc.activity_at_utc AS LastActivityAtUtc,
            pc.unread_count AS UnreadCount,
            pc.is_muted AS IsMuted
        FROM paged_conversations pc
        LEFT JOIN ekip e ON e.id = pc.ekip_id
        LEFT JOIN user_account u1 ON u1.id = pc.participant_one_id
        LEFT JOIN user_profile p1 ON p1.user_id = pc.participant_one_id
        LEFT JOIN user_account u2 ON u2.id = pc.participant_two_id
        LEFT JOIN user_profile p2 ON p2.user_id = pc.participant_two_id
        ORDER BY pc.activity_at_utc DESC, pc.id DESC;
        """;

    private const string ConversationsFirstPageSql =
        ConversationsCtePrefix + ConversationsCteSuffix;

    private const string ConversationsNextPageSql =
        ConversationsCtePrefix +
        "\n      AND (COALESCE(c.last_message_at_utc, c.created_at_utc), c.id) < (@CursorActivityUtc, @CursorId)" +
        ConversationsCteSuffix;

    private const string CheckParticipantAccessSql = """
        SELECT 1
        FROM conversation_participant
        WHERE conversation_id = @ConversationId
          AND user_id = @ViewerUserId
          AND is_active = TRUE;
        """;

    private const string MessagesSelectClause = """
        SELECT
            m.id AS Id,
            m.conversation_id AS ConversationId,
            m.sender_id AS SenderId,
            u.username AS SenderUsername,
            p.first_name AS SenderFirstName,
            p.last_name AS SenderLastName,
            p.avatar_asset_id AS SenderAvatarAssetId,
            m.reply_to_message_id AS ReplyToMessageId,
            m.type AS Type,
            m.content_text AS ContentText,
            m.attachment AS AttachmentJson,
            ST_Y(m.location::geometry) AS Latitude,
            ST_X(m.location::geometry) AS Longitude,
            m.referenced_entity_id AS ReferencedEntityId,
            m.is_edited AS IsEdited,
            m.is_pinned AS IsPinned,
            m.created_at_utc AS CreatedAtUtc
        FROM chat_message m
        INNER JOIN user_account u ON u.id = m.sender_id
        INNER JOIN user_profile p ON p.user_id = m.sender_id
        WHERE m.conversation_id = @ConversationId
          AND m.is_deleted = FALSE
        """;

    private const string MessagesOrderLimit = """

        ORDER BY m.id DESC
        LIMIT @FetchLimit;
        """;

    private const string MessagesFirstPageSql =
        MessagesSelectClause + MessagesOrderLimit;

    private const string MessagesNextPageSql =
        MessagesSelectClause +
        "\n  AND m.id < @CursorId" +
        MessagesOrderLimit;

    public async Task<CursorPagedResult<ConversationListItemDto>> GetConversationsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<ConversationListCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<ConversationListItemDto>.Empty;

        var sql = decodedCursor.HasValue ? ConversationsNextPageSql : ConversationsFirstPageSql;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                CursorActivityUtc = decodedCursor.HasValue
                    ? DateTime.SpecifyKind(decodedCursor.Value.LastActivityUtc, DateTimeKind.Utc)
                    : DateTime.MinValue,
                CursorId = decodedCursor?.Id ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ConversationRow>(command);
        var items = rows.Select(r => new ConversationListItemDto(
            r.Id,
            (ConversationType)r.ConversationType,
            r.EkipId,
            r.DisplayName ?? "Chat",
            r.AvatarAssetId,
            r.LastMessagePreview,
            r.LastMessageAtUtc,
            DateTime.SpecifyKind(r.LastActivityAtUtc, DateTimeKind.Utc),
            r.UnreadCount,
            r.IsMuted,
            ParseThemeAssetId(r.ThemeJson))).ToList();

        return CursorPagedResult<ConversationListItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new ConversationListCursor(
                item.LastActivityAtUtc,
                item.Id)));
    }

    public async Task<CursorPagedResult<ChatMessageItemDto?>> GetMessagesAsync(
        Guid conversationId,
        Guid viewerUserId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<ChatMessageItemDto?>.Empty;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var hasAccess = await connection.ExecuteScalarAsync<int?>(
            new CommandDefinition(
                CheckParticipantAccessSql,
                new { ConversationId = conversationId, ViewerUserId = viewerUserId },
                cancellationToken: cancellationToken));

        if (!hasAccess.HasValue)
            return null;

        var sql = cursorId.HasValue ? MessagesNextPageSql : MessagesFirstPageSql;

        var command = new CommandDefinition(
            sql,
            new
            {
                ConversationId = conversationId,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ChatMessageRow>(command);
        var items = rows.Select(r => MapToMessageDto(r, viewerUserId)).ToList();

        return CursorPagedResult<ChatMessageItemDto?>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    private static ChatMessageItemDto MapToMessageDto(ChatMessageRow r, Guid viewerUserId)
    {
        ChatAttachmentDto? attachment = null;
        if (!string.IsNullOrWhiteSpace(r.AttachmentJson))
        {
            attachment = JsonSerializer.Deserialize<ChatAttachmentDto>(r.AttachmentJson, JsonOptions);
        }

        return new ChatMessageItemDto(
            r.Id,
            r.ConversationId,
            r.SenderId,
            r.SenderUsername,
            r.SenderFirstName,
            r.SenderLastName,
            r.SenderAvatarAssetId,
            r.ReplyToMessageId,
            (ChatMessageType)r.Type,
            r.ContentText,
            attachment,
            r.Latitude,
            r.Longitude,
            r.ReferencedEntityId,
            r.IsEdited,
            r.IsPinned,
            IsMine: r.SenderId == viewerUserId,
            r.CreatedAtUtc);
    }

    private sealed class ConversationRow
    {
        public Guid Id { get; init; }
        public int ConversationType { get; init; }
        public Guid? EkipId { get; init; }
        public string? DisplayName { get; init; }
        public Guid? AvatarAssetId { get; init; }
        public string? LastMessagePreview { get; init; }
        public DateTime? LastMessageAtUtc { get; init; }
        public DateTime LastActivityAtUtc { get; init; }
        public int UnreadCount { get; init; }
        public bool IsMuted { get; init; }
        public string? ThemeJson { get; init; }
    }

    private sealed class ChatMessageRow
    {
        public Guid Id { get; init; }
        public Guid ConversationId { get; init; }
        public Guid SenderId { get; init; }
        public string SenderUsername { get; init; } = null!;
        public string SenderFirstName { get; init; } = null!;
        public string SenderLastName { get; init; } = null!;
        public Guid? SenderAvatarAssetId { get; init; }
        public Guid? ReplyToMessageId { get; init; }
        public int Type { get; init; }
        public string? ContentText { get; init; }
        public string? AttachmentJson { get; init; }
        public double? Latitude { get; init; }
        public double? Longitude { get; init; }
        public Guid? ReferencedEntityId { get; init; }
        public bool IsEdited { get; init; }
        public bool IsPinned { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
    private const string GetEkipConversationSql = """
        SELECT
            c.id AS Id,
            c.conversation_type AS ConversationType,
            c.ekip_id AS EkipId,
            e.title AS DisplayName,
            e.media_asset_ids[1] AS AvatarAssetId,
            c.last_message_preview AS LastMessagePreview,
            c.theme::text AS ThemeJson,
            c.last_message_at_utc AS LastMessageAtUtc,
            COALESCE(c.last_message_at_utc, c.created_at_utc) AS LastActivityAtUtc,
            COALESCE(cp.unread_count, 0) AS UnreadCount,
            COALESCE(cp.is_muted, FALSE) AS IsMuted,
            (cp.id IS NOT NULL AND cp.is_active = TRUE) AS IsActiveParticipant
        FROM conversation c
        INNER JOIN ekip e ON e.id = c.ekip_id
        LEFT JOIN conversation_participant cp
            ON cp.conversation_id = c.id
           AND cp.user_id = @ViewerUserId
        WHERE c.conversation_type = @GroupConversationType
          AND c.ekip_id = @EkipId
          AND c.is_deleted = FALSE
        LIMIT 1;
        """;

    public async Task<(bool Exists, bool IsActiveParticipant, ConversationListItemDto? Conversation)> GetEkipConversationAsync(
        Guid ekipId,
        Guid viewerUserId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<EkipConversationRow>(new CommandDefinition(
            GetEkipConversationSql,
            new
            {
                EkipId = ekipId,
                ViewerUserId = viewerUserId,
                GroupConversationType = (int)ConversationType.Group
            },
            cancellationToken: cancellationToken));

        if (row is null)
            return (false, false, null);

        if (!row.IsActiveParticipant)
            return (true, false, null);

        var dto = new ConversationListItemDto(
            row.Id,
            (ConversationType)row.ConversationType,
            row.EkipId,
            row.DisplayName ?? "Ekip Chat",
            row.AvatarAssetId,
            row.LastMessagePreview,
            row.LastMessageAtUtc,
            DateTime.SpecifyKind(row.LastActivityAtUtc, DateTimeKind.Utc),
            row.UnreadCount,
            row.IsMuted,
            ParseThemeAssetId(row.ThemeJson));

        return (true, true, dto);
    }

    private static Guid? ParseThemeAssetId(string? themeJson)
    {
        if (string.IsNullOrWhiteSpace(themeJson))
            return null;

        var parsed = JsonSerializer.Deserialize<ChatThemeRow>(themeJson, JsonOptions);
        return parsed?.BackgroundAssetId;
    }

    private sealed class ChatThemeRow
    {
        public Guid? BackgroundAssetId { get; init; }
    }

    private sealed class EkipConversationRow
    {
        public Guid Id { get; init; }
        public int ConversationType { get; init; }
        public Guid? EkipId { get; init; }
        public string? DisplayName { get; init; }
        public Guid? AvatarAssetId { get; init; }
        public string? LastMessagePreview { get; init; }
        public DateTime? LastMessageAtUtc { get; init; }
        public DateTime LastActivityAtUtc { get; init; }
        public int UnreadCount { get; init; }
        public bool IsMuted { get; init; }
        public bool IsActiveParticipant { get; init; }
        public string? ThemeJson { get; init; }
    }
}