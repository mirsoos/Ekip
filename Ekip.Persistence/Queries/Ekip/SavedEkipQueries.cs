using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Persistence.Queries.Ekip;

internal sealed class SavedEkipQueries(ISqlConnectionFactory connectionFactory) : ISavedEkipQueries
{
    private const string BaseSql = """
        SELECT
            se.id AS BookmarkId,
            se.created_at_utc AS SavedAtUtc,
            e.id AS Id,
            e.creator_id AS CreatorId,
            u.username AS CreatorUsername,
            p.avatar_asset_id AS CreatorAvatarAssetId,
            e.title AS Title,
            e.category AS Category,
            e.sub_category AS SubCategory,
            e.city_id AS CityId,
            e.location_name AS LocationName,
            e.is_details_private AS IsDetailsPrivate,
            ST_Y(e.public_map_point::geometry) AS PublicLatitude,
            ST_X(e.public_map_point::geometry) AS PublicLongitude,
            e.host_composition AS HostComposition,
            e.min_members AS MinMembers,
            e.max_members AS MaxMembers,
            e.approved_members_count AS ApprovedMembersCount,
            e.duration_hours AS DurationHours,
            e.estimated_cost AS EstimatedCost,
            e.event_date_time_utc AS EventDateTimeUtc,
            e.join_deadline_utc AS JoinDeadlineUtc,
            e.lifecycle_status AS LifecycleStatus,
            e.tags AS Tags,
            e.media_asset_ids AS MediaAssetIds
        FROM saved_ekip se
        INNER JOIN ekip e ON e.id = se.ekip_id
        INNER JOIN user_account u ON u.id = e.creator_id
        INNER JOIN user_profile p ON p.user_id = e.creator_id
        WHERE se.user_id = @UserId
          AND e.is_deleted = FALSE
        """;

    private const string OrderLimitSql = "\nORDER BY se.id DESC\nLIMIT @FetchLimit;";
    private const string FirstPageSql = BaseSql + OrderLimitSql;
    private const string NextPageSql = BaseSql + "\n  AND se.id < @CursorId" + OrderLimitSql;

    public async Task<CursorPagedResult<SavedEkipItemDto>> GetUserSavedEkipsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<SavedEkipItemDto>.Empty;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var sql = cursorId.HasValue ? NextPageSql : FirstPageSql;
        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<SavedEkipRow>(command);
        var items = rows.Select(r => new SavedEkipItemDto(
            BookmarkId: r.BookmarkId,
            SavedAtUtc: r.SavedAtUtc,
            Ekip: new EkipFeedItemDto(
                r.Id,
                r.CreatorId,
                r.CreatorUsername,
                r.CreatorAvatarAssetId,
                r.Title,
                (EkipCategory)r.Category,
                r.SubCategory,
                r.CityId,
                r.LocationName,
                r.IsDetailsPrivate,
                r.PublicLatitude,
                r.PublicLongitude,
                DistanceMeters: null,
                (EkipComposition)r.HostComposition,
                r.MinMembers,
                r.MaxMembers,
                r.ApprovedMembersCount,
                r.DurationHours,
                r.EstimatedCost,
                r.EventDateTimeUtc,
                r.JoinDeadlineUtc,
                (EkipLifecycleStatus)r.LifecycleStatus,
                r.Tags ?? [],
                r.MediaAssetIds is { Length: > 0 } ? r.MediaAssetIds[0] : null)))
            .ToList();

        return CursorPagedResult<SavedEkipItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.BookmarkId));
    }

    private sealed class SavedEkipRow
    {
        public Guid BookmarkId { get; init; }
        public DateTime SavedAtUtc { get; init; }
        public Guid Id { get; init; }
        public Guid CreatorId { get; init; }
        public string CreatorUsername { get; init; } = null!;
        public Guid? CreatorAvatarAssetId { get; init; }
        public string Title { get; init; } = null!;
        public int Category { get; init; }
        public string SubCategory { get; init; } = null!;
        public Guid CityId { get; init; }
        public string LocationName { get; init; } = null!;
        public bool IsDetailsPrivate { get; init; }
        public double PublicLatitude { get; init; }
        public double PublicLongitude { get; init; }
        public int HostComposition { get; init; }
        public int MinMembers { get; init; }
        public int? MaxMembers { get; init; }
        public int ApprovedMembersCount { get; init; }
        public double DurationHours { get; init; }
        public decimal? EstimatedCost { get; init; }
        public DateTime EventDateTimeUtc { get; init; }
        public DateTime JoinDeadlineUtc { get; init; }
        public int LifecycleStatus { get; init; }
        public string[]? Tags { get; init; }
        public Guid[]? MediaAssetIds { get; init; }
    }
}