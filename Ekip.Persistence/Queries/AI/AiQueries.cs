using System.Text.Json;
using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Enums.AI;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.User;

namespace Ekip.Persistence.Queries.AI;

internal sealed class AiQueries(ISqlConnectionFactory connectionFactory) : IAiQueries
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string GetConversationsFirstPageSql = """
        SELECT
            id AS Id,
            title AS Title,
            context_mode AS ContextMode,
            total_tokens_used AS TotalTokensUsed,
            last_activity_at_utc AS LastActivityAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM ai_conversation
        WHERE user_id = @UserId
          AND is_deleted = FALSE
        ORDER BY last_activity_at_utc DESC, id DESC
        LIMIT @FetchLimit;
        """;

    private const string GetConversationsNextPageSql = """
        SELECT
            id AS Id,
            title AS Title,
            context_mode AS ContextMode,
            total_tokens_used AS TotalTokensUsed,
            last_activity_at_utc AS LastActivityAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM ai_conversation
        WHERE user_id = @UserId
          AND is_deleted = FALSE
          AND (last_activity_at_utc, id) < (@CursorLastActivityAtUtc, @CursorId)
        ORDER BY last_activity_at_utc DESC, id DESC
        LIMIT @FetchLimit;
        """;

    private const string GetConversationAccessSql = """
        SELECT
            id AS Id,
            user_id AS UserId,
            context_mode AS ContextMode
        FROM ai_conversation
        WHERE id = @ConversationId
          AND is_deleted = FALSE;
        """;

    private const string GetMessagesFirstPageSql = """
        SELECT
            id AS Id,
            ai_conversation_id AS ConversationId,
            sent_by_user AS SentByUser,
            content AS Content,
            tokens_used AS TokensUsed,
            suggested_ekip_ids AS SuggestedEkipIds,
            created_at_utc AS CreatedAtUtc
        FROM ai_message
        WHERE ai_conversation_id = @ConversationId
        ORDER BY id DESC
        LIMIT @FetchLimit;
        """;

    private const string GetMessagesNextPageSql = """
        SELECT
            id AS Id,
            ai_conversation_id AS ConversationId,
            sent_by_user AS SentByUser,
            content AS Content,
            tokens_used AS TokensUsed,
            suggested_ekip_ids AS SuggestedEkipIds,
            created_at_utc AS CreatedAtUtc
        FROM ai_message
        WHERE ai_conversation_id = @ConversationId
          AND id < @CursorId
        ORDER BY id DESC
        LIMIT @FetchLimit;
        """;

    private const string GetUserQuotaAndContextSql = """
        SELECT
            us.expires_at_utc AS SubscriptionExpiresAtUtc,
            sp.entitlements::text AS ActivePlanEntitlementsJson,
            fp.entitlements::text AS FreePlanEntitlementsJson,
            us.quota_usage::text AS QuotaUsageJson,
            p.city_id AS CityId,
            p.first_name AS FirstName,
            p.bio AS Bio,
            p.job_title AS JobTitle,
            p.mbti_types AS MbtiTypes,
            p.interests AS Interests,
            co.default_time_zone_id AS TimeZoneId,
            v.ai_persona_summary AS PersonaSummary,
            v.personality_vector::real[] AS PersonalityVector
        FROM user_account u
        LEFT JOIN user_profile p ON p.user_id = u.id
        LEFT JOIN city c ON c.id = p.city_id
        LEFT JOIN country co ON co.id = c.country_id
        LEFT JOIN user_subscription us ON us.user_id = u.id
        LEFT JOIN subscription_plan sp ON sp.id = us.subscription_plan_id
        LEFT JOIN user_identity_vector v ON v.user_id = u.id
        LEFT JOIN LATERAL (
            SELECT f.entitlements
            FROM subscription_plan f
            WHERE f.code = 'FREE_TIER'
              AND f.is_active = TRUE
            LIMIT 1
        ) fp ON TRUE
        WHERE u.id = @UserId
          AND u.is_deleted = FALSE;
        """;

    private const string GetEkipEmbeddingSourceSql = """
        SELECT
            id AS EkipId,
            city_id AS CityId,
            title AS Title,
            description AS Description,
            category AS Category,
            sub_category AS SubCategory,
            tags AS Tags
        FROM ekip
        WHERE id = @EkipId
          AND is_deleted = FALSE
        LIMIT 1;
        """;

    private const string DiscoveryCandidatesWithVectorSql = """
        SELECT
            e.id AS EkipId,
            e.title AS Title,
            e.category AS Category,
            e.sub_category AS SubCategory,
            e.location_name AS LocationName,
            e.event_date_time_utc AS EventDateTimeUtc
        FROM ekip_semantic_vector esv
        INNER JOIN ekip e ON e.id = esv.ekip_id
        WHERE esv.is_available = TRUE
          AND (@CityId IS NULL OR esv.city_id = @CityId)
          AND e.is_deleted = FALSE
          AND e.lifecycle_status = @PublishedStatus
          AND e.moderation_status = @ApprovedModerationStatus
          AND e.join_deadline_utc > @UtcNow
        ORDER BY esv.content_vector <=> CAST(@UserVector AS vector(1536)), e.event_date_time_utc ASC
        LIMIT @Limit;
        """;

    private const string DiscoveryCandidatesFallbackSql = """
        SELECT
            e.id AS EkipId,
            e.title AS Title,
            e.category AS Category,
            e.sub_category AS SubCategory,
            e.location_name AS LocationName,
            e.event_date_time_utc AS EventDateTimeUtc
        FROM ekip e
        WHERE (@CityId IS NULL OR e.city_id = @CityId)
          AND e.is_deleted = FALSE
          AND e.lifecycle_status = @PublishedStatus
          AND e.moderation_status = @ApprovedModerationStatus
          AND e.join_deadline_utc > @UtcNow
        ORDER BY e.event_date_time_utc ASC, e.id ASC
        LIMIT @Limit;
        """;

    private const string GetMemoryUserSnapshotSql = """
        SELECT
            p.user_id AS UserId,
            p.city_id AS CityId,
            p.user_gender AS UserGender,
            EXTRACT(YEAR FROM p.birth_date)::int AS BirthYear,
            p.bio AS Bio,
            p.interests AS Interests,
            COALESCE(g.current_level, 1) AS CurrentLevel,
            COALESCE(g.total_honor, 0) AS TotalHonor
        FROM user_profile p
        INNER JOIN user_account u ON u.id = p.user_id
        LEFT JOIN user_gamification_summary g ON g.user_id = p.user_id
        WHERE p.user_id = @UserId
          AND u.is_deleted = FALSE;
        """;

    public async Task<CursorPagedResult<AiConversationSummaryDto>> GetUserConversationsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<AiConversationListCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<AiConversationSummaryDto>.Empty;

        var sql = decodedCursor.HasValue
            ? GetConversationsNextPageSql
            : GetConversationsFirstPageSql;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                CursorLastActivityAtUtc = decodedCursor.HasValue
                    ? DateTime.SpecifyKind(decodedCursor.Value.LastActivityAtUtc, DateTimeKind.Utc)
                    : DateTime.MinValue,
                CursorId = decodedCursor?.Id ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ConversationRow>(command);
        var items = rows.Select(r => new AiConversationSummaryDto(
            r.Id,
            r.Title,
            (AIContextMode)r.ContextMode,
            r.TotalTokensUsed,
            r.LastActivityAtUtc,
            r.CreatedAtUtc)).ToList();

        return CursorPagedResult<AiConversationSummaryDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new AiConversationListCursor(
                DateTime.SpecifyKind(item.LastActivityAtUtc, DateTimeKind.Utc),
                item.Id)));
    }

    public async Task<AiConversationAccessDto?> GetConversationAccessAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetConversationAccessSql,
            new { ConversationId = conversationId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<ConversationAccessRow>(command);
        return row is null
            ? null
            : new AiConversationAccessDto(row.Id, row.UserId, (AIContextMode)row.ContextMode);
    }

    public async Task<CursorPagedResult<AiMessageDto>> GetConversationMessagesAsync(
        Guid conversationId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<AiMessageDto>.Empty;

        var sql = cursorId.HasValue
            ? GetMessagesNextPageSql
            : GetMessagesFirstPageSql;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                ConversationId = conversationId,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<MessageRow>(command);
        var items = rows.Select(r => new AiMessageDto(
            r.Id,
            r.ConversationId,
            r.SentByUser,
            r.Content,
            r.TokensUsed,
            r.SuggestedEkipIds ?? [],
            r.CreatedAtUtc)).ToList();

        return CursorPagedResult<AiMessageDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    public async Task<AiUserMemorySnapshotDto?> GetMemoryExtractionUserSnapshotAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetMemoryUserSnapshotSql,
            new { UserId = userId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<MemorySnapshotRow>(command);
        if (row is null)
            return null;

        return new AiUserMemorySnapshotDto(
            row.UserId,
            row.CityId,
            (Gender)row.UserGender,
            row.BirthYear,
            row.Bio,
            row.Interests ?? [],
            row.CurrentLevel,
            row.TotalHonor);
    }

    public async Task<AiUserQuotaContextDto> GetUserQuotaAndContextAsync(
        Guid userId,
        DateTime utcNow,
        int defaultFreeDailyQuota,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetUserQuotaAndContextSql,
            new { UserId = userId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<QuotaContextRow>(command);
        if (row is null)
            return new AiUserQuotaContextDto(defaultFreeDailyQuota, 0, null, null, null);

        var isSubscriptionActive = row.ActivePlanEntitlementsJson is not null
            && (row.SubscriptionExpiresAtUtc is null || row.SubscriptionExpiresAtUtc.Value > utcNow);

        int? effectiveLimit = null;
        if (isSubscriptionActive)
            effectiveLimit = ExtractDailyAiQuota(row.ActivePlanEntitlementsJson);

        effectiveLimit ??= ExtractDailyAiQuota(row.FreePlanEntitlementsJson);
        var dailyLimit = effectiveLimit ?? defaultFreeDailyQuota;

        var dbUsedToday = 0;
        if (!string.IsNullOrWhiteSpace(row.QuotaUsageJson))
        {
            var quota = JsonSerializer.Deserialize<QuotaUsageJsonRow>(row.QuotaUsageJson, JsonOptions);
            if (quota is not null && quota.ResetAtUtc.HasValue && quota.ResetAtUtc.Value > utcNow)
                dbUsedToday = Math.Max(0, quota.Used);
        }

        return new AiUserQuotaContextDto(
            dailyLimit,
            dbUsedToday,
            row.CityId,
            row.PersonaSummary,
            row.PersonalityVector,
            row.FirstName,
            row.Bio,
            row.JobTitle,
            row.MbtiTypes.HasValue ? (PersonalMbtiTypes)row.MbtiTypes.Value : null,
            row.Interests,
            row.TimeZoneId);
    }

    public async Task<IReadOnlyList<AiCandidateEkipDto>> FindDiscoveryCandidateEkipsAsync(
        Guid? cityId,
        float[]? userVector,
        DateTime utcNow,
        int limit,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var hasValidVector = HasNonZeroVector(userVector);
        var parameters = new
        {
            CityId = cityId,
            UserVector = hasValidVector ? userVector : null,
            PublishedStatus = (int)EkipLifecycleStatus.Published,
            ApprovedModerationStatus = (int)EkipModerationStatus.Approved,
            UtcNow = utcNow,
            Limit = limit
        };

        IEnumerable<CandidateEkipRow> rows;
        if (hasValidVector)
        {
            // SET LOCAL only takes effect inside a transaction in PostgreSQL.
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await connection.ExecuteAsync(new CommandDefinition(
                "SET LOCAL hnsw.iterative_scan = 'relaxed_order';",
                transaction: transaction,
                cancellationToken: cancellationToken));

            rows = await connection.QueryAsync<CandidateEkipRow>(new CommandDefinition(
                DiscoveryCandidatesWithVectorSql,
                parameters,
                transaction: transaction,
                cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            rows = await connection.QueryAsync<CandidateEkipRow>(new CommandDefinition(
                DiscoveryCandidatesFallbackSql,
                parameters,
                cancellationToken: cancellationToken));
        }

        return rows.Select(r => new AiCandidateEkipDto(
            r.EkipId,
            r.Title,
            (EkipCategory)r.Category,
            r.SubCategory,
            r.LocationName,
            r.EventDateTimeUtc)).ToList();
    }

    public async Task<AiEkipEmbeddingSourceDto?> GetEkipEmbeddingSourceAsync(
        Guid ekipId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<EkipEmbeddingSourceRow>(new CommandDefinition(
            GetEkipEmbeddingSourceSql,
            new { EkipId = ekipId },
            cancellationToken: cancellationToken));

        return row is null
            ? null
            : new AiEkipEmbeddingSourceDto(
                row.EkipId,
                row.CityId,
                row.Title,
                row.Description,
                (EkipCategory)row.Category,
                row.SubCategory,
                row.Tags ?? []);
    }

    private static bool HasNonZeroVector(float[]? vector)
    {
        if (vector is not { Length: UserIdentityVector.VectorDimensions })
            return false;

        foreach (var v in vector)
        {
            if (v != 0f && float.IsFinite(v))
                return true;
        }

        return false;
    }

    private static int? ExtractDailyAiQuota(string? entitlementsJson)
    {
        if (string.IsNullOrWhiteSpace(entitlementsJson))
            return null;

        var parsed = JsonSerializer.Deserialize<EntitlementsJsonRow>(entitlementsJson, JsonOptions);
        return parsed?.DailyAiMessagesQuota;
    }

    private sealed class ConversationRow
    {
        public Guid Id { get; init; }
        public string? Title { get; init; }
        public int ContextMode { get; init; }
        public int TotalTokensUsed { get; init; }
        public DateTime LastActivityAtUtc { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class MessageRow
    {
        public Guid Id { get; init; }
        public Guid ConversationId { get; init; }
        public bool SentByUser { get; init; }
        public string Content { get; init; } = null!;
        public int TokensUsed { get; init; }
        public Guid[]? SuggestedEkipIds { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class QuotaContextRow
    {
        public DateTime? SubscriptionExpiresAtUtc { get; init; }
        public string? ActivePlanEntitlementsJson { get; init; }
        public string? FreePlanEntitlementsJson { get; init; }
        public string? QuotaUsageJson { get; init; }
        public Guid? CityId { get; init; }
        public string? FirstName { get; init; }
        public string? Bio { get; init; }
        public string? JobTitle { get; init; }
        public int? MbtiTypes { get; init; }
        public string[]? Interests { get; init; }
        public string? TimeZoneId { get; init; }
        public string? PersonaSummary { get; init; }
        public float[]? PersonalityVector { get; init; }
    }

    private sealed class EkipEmbeddingSourceRow
    {
        public Guid EkipId { get; init; }
        public Guid CityId { get; init; }
        public string Title { get; init; } = null!;
        public string Description { get; init; } = null!;
        public int Category { get; init; }
        public string SubCategory { get; init; } = null!;
        public string[]? Tags { get; init; }
    }

    private sealed class EntitlementsJsonRow
    {
        public int DailyAiMessagesQuota { get; init; }
    }

    private sealed class QuotaUsageJsonRow
    {
        public int Used { get; init; }
        public DateTime? ResetAtUtc { get; init; }
    }

    private sealed class CandidateEkipRow
    {
        public Guid EkipId { get; init; }
        public string Title { get; init; } = null!;
        public int Category { get; init; }
        public string SubCategory { get; init; } = null!;
        public string LocationName { get; init; } = null!;
        public DateTime EventDateTimeUtc { get; init; }
    }

    private sealed class ConversationAccessRow
    {
        public Guid Id { get; init; }
        public Guid UserId { get; init; }
        public int ContextMode { get; init; }
    }
    private sealed class MemorySnapshotRow
    {
        public Guid UserId { get; init; }
        public Guid? CityId { get; init; }
        public int UserGender { get; init; }
        public int BirthYear { get; init; }
        public string? Bio { get; init; }
        public string[]? Interests { get; init; }
        public int CurrentLevel { get; init; }
        public int TotalHonor { get; init; }
    }
}