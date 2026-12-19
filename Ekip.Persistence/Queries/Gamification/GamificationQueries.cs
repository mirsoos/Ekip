using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;

namespace Ekip.Persistence.Queries.Gamification;

internal sealed class GamificationQueries(ISqlConnectionFactory connectionFactory) : IGamificationQueries
{
    private const string FirstPageSql = """
        SELECT
            id AS Id,
            event_type AS EventType,
            xp_delta AS XpDelta,
            xp_balance_after AS XpBalanceAfter,
            honor_delta AS HonorDelta,
            honor_balance_after AS HonorBalanceAfter,
            description AS Description,
            reference_entity_type AS ReferenceEntityType,
            reference_entity_id AS ReferenceEntityId,
            created_at_utc AS CreatedAtUtc
        FROM reputation_ledger
        WHERE user_id = @UserId
        ORDER BY id DESC
        LIMIT @FetchLimit;
        """;

    private const string NextPageSql = """
        SELECT
            id AS Id,
            event_type AS EventType,
            xp_delta AS XpDelta,
            xp_balance_after AS XpBalanceAfter,
            honor_delta AS HonorDelta,
            honor_balance_after AS HonorBalanceAfter,
            description AS Description,
            reference_entity_type AS ReferenceEntityType,
            reference_entity_id AS ReferenceEntityId,
            created_at_utc AS CreatedAtUtc
        FROM reputation_ledger
        WHERE user_id = @UserId
          AND id < @CursorId
        ORDER BY id DESC
        LIMIT @FetchLimit;
        """;

    public async Task<CursorPagedResult<ReputationLedgerItemDto>> GetReputationHistoryAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<ReputationLedgerItemDto>.Empty;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var fetchLimit = pageSize + 1;
        var sql = cursorId.HasValue ? NextPageSql : FirstPageSql;

        var command = new CommandDefinition(
            sql,
            new { UserId = userId, CursorId = cursorId, FetchLimit = fetchLimit },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ReputationLedgerRow>(command);

        var items = rows
            .Select(r => new ReputationLedgerItemDto(
                r.Id,
                r.EventType,
                r.XpDelta,
                r.XpBalanceAfter,
                r.HonorDelta,
                r.HonorBalanceAfter,
                r.Description,
                r.ReferenceEntityType,
                r.ReferenceEntityId,
                r.CreatedAtUtc))
            .ToList();

        return CursorPagedResult<ReputationLedgerItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    private const string GetUserBadgesSql = """
        SELECT
            b.id AS BadgeId,
            b.code AS Code,
            b.title AS Title,
            b.description AS Description,
            b.icon_key AS IconKey,
            b.condition_type AS ConditionType,
            b.trigger_event_type AS TriggerEventType,
            b.threshold AS Threshold,
            (ub.id IS NOT NULL) AS IsUnlocked,
            ub.unlocked_at_utc AS UnlockedAtUtc
        FROM badge b
        LEFT JOIN user_badge ub
            ON ub.badge_id = b.id
           AND ub.user_id = @UserId
        WHERE b.is_active = true
        ORDER BY (ub.id IS NOT NULL) DESC, b.sort_order ASC, b.id ASC;
        """;

    private const string GetUserMissionsSql = """
        SELECT
            m.id AS MissionId,
            m.code AS Code,
            m.title AS Title,
            m.description AS Description,
            m.recurrence AS Recurrence,
            m.trigger_event_type AS TriggerEventType,
            CASE m.recurrence
                WHEN @DailyRecurrence THEN @DailyKey
                WHEN @WeeklyRecurrence THEN @WeeklyKey
                WHEN @MonthlyRecurrence THEN @MonthlyKey
                ELSE @OneTimeKey
            END AS PeriodKey,
            COALESCE(p.current_count, 0) AS CurrentCount,
            m.target_count AS TargetCount,
            m.reward_xp AS RewardXp,
            m.reward_honor AS RewardHonor,
            m.reward_badge_id AS RewardBadgeId,
            COALESCE(p.is_completed, false) AS IsCompleted,
            p.completed_at_utc AS CompletedAtUtc,
            COALESCE(p.is_claimed, false) AS IsClaimed,
            p.claimed_at_utc AS ClaimedAtUtc
        FROM mission m
        LEFT JOIN user_mission_progress p
            ON p.mission_id = m.id
           AND p.user_id = @UserId
           AND p.period_key = CASE m.recurrence
                WHEN @DailyRecurrence THEN @DailyKey
                WHEN @WeeklyRecurrence THEN @WeeklyKey
                WHEN @MonthlyRecurrence THEN @MonthlyKey
                ELSE @OneTimeKey
           END
        WHERE m.is_active = true
        ORDER BY m.sort_order ASC, m.id ASC;
        """;

    public async Task<IReadOnlyList<UserBadgeDto>> GetUserBadgesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetUserBadgesSql,
            new { UserId = userId },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<UserBadgeRow>(command);

        return rows
            .Select(r => new UserBadgeDto(
                r.BadgeId,
                r.Code,
                r.Title,
                r.Description,
                r.IconKey,
                (BadgeConditionType)r.ConditionType,
                r.TriggerEventType.HasValue ? (ReputationEventType)r.TriggerEventType.Value : null,
                r.Threshold,
                r.IsUnlocked,
                r.UnlockedAtUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<UserMissionDto>> GetUserMissionsAsync(
         Guid userId,
         DateTime utcNow,
         CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetUserMissionsSql,
            new
            {
                UserId = userId,
                DailyRecurrence = (int)MissionRecurrence.Daily,
                WeeklyRecurrence = (int)MissionRecurrence.Weekly,
                MonthlyRecurrence = (int)MissionRecurrence.Monthly,
                OneTimeKey = Mission.GetPeriodKey(MissionRecurrence.OneTime, utcNow),
                DailyKey = Mission.GetPeriodKey(MissionRecurrence.Daily, utcNow),
                WeeklyKey = Mission.GetPeriodKey(MissionRecurrence.Weekly, utcNow),
                MonthlyKey = Mission.GetPeriodKey(MissionRecurrence.Monthly, utcNow)
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<UserMissionRow>(command);

        return rows
            .Select(r => new UserMissionDto(
                r.MissionId,
                r.Code,
                r.Title,
                r.Description,
                (MissionRecurrence)r.Recurrence,
                (ReputationEventType)r.TriggerEventType,
                r.PeriodKey,
                r.CurrentCount,
                r.TargetCount,
                r.RewardXp,
                r.RewardHonor,
                r.RewardBadgeId,
                r.IsCompleted,
                r.CompletedAtUtc,
                r.IsClaimed,
                r.ClaimedAtUtc))
            .ToList();
    }

    private sealed class UserBadgeRow
    {
        public Guid BadgeId { get; init; }
        public string Code { get; init; } = null!;
        public string Title { get; init; } = null!;
        public string Description { get; init; } = null!;
        public string IconKey { get; init; } = null!;
        public int ConditionType { get; init; }
        public int? TriggerEventType { get; init; }
        public int Threshold { get; init; }
        public bool IsUnlocked { get; init; }
        public DateTime? UnlockedAtUtc { get; init; }
    }

    private sealed class UserMissionRow
    {
        public Guid MissionId { get; init; }
        public string Code { get; init; } = null!;
        public string Title { get; init; } = null!;
        public string Description { get; init; } = null!;
        public int Recurrence { get; init; }
        public int TriggerEventType { get; init; }
        public string PeriodKey { get; init; } = null!;
        public int CurrentCount { get; init; }
        public int TargetCount { get; init; }
        public int RewardXp { get; init; }
        public int RewardHonor { get; init; }
        public Guid? RewardBadgeId { get; init; }
        public bool IsCompleted { get; init; }
        public DateTime? CompletedAtUtc { get; init; }
        public bool IsClaimed { get; init; }
        public DateTime? ClaimedAtUtc { get; init; }
    }

    private sealed class ReputationLedgerRow
    {
        public Guid Id { get; init; }
        public ReputationEventType EventType { get; init; }
        public int XpDelta { get; init; }
        public int XpBalanceAfter { get; init; }
        public int HonorDelta { get; init; }
        public int HonorBalanceAfter { get; init; }
        public string? Description { get; init; }
        public string? ReferenceEntityType { get; init; }
        public Guid? ReferenceEntityId { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}