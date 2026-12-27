using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using System.Text;
using System.Text.Json;

namespace Ekip.Persistence.Queries.Ekip;

internal sealed class EkipQueries(ISqlConnectionFactory connectionFactory) : IEkipQueries
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string GetDetailsSql = """
        WITH viewer_access AS (
            SELECT
                e.id,
                (
                    NOT e.is_details_private
                    OR (
                        @ViewerUserId IS NOT NULL
                        AND (
                            e.creator_id = @ViewerUserId
                            OR EXISTS (
                                SELECT 1
                                FROM ekip_member m
                                WHERE m.ekip_id = e.id
                                  AND m.user_id = @ViewerUserId
                                  AND m.membership_status = @ActiveMembershipStatus
                            )
                        )
                    )
                ) AS can_view_exact
            FROM ekip e
            WHERE e.id = @EkipId
              AND e.is_deleted = FALSE
        )
        SELECT
            e.id AS Id,
            e.creator_id AS CreatorId,
            u.username AS CreatorUsername,
            p.first_name AS CreatorFirstName,
            p.last_name AS CreatorLastName,
            p.avatar_asset_id AS CreatorAvatarAssetId,
            e.title AS Title,
            e.description AS Description,
            e.category AS Category,
            e.sub_category AS SubCategory,
            e.city_id AS CityId,
            e.location_name AS LocationName,
            CASE WHEN va.can_view_exact THEN e.address_detail ELSE NULL END AS AddressDetail,
            e.is_details_private AS IsDetailsPrivate,
            va.can_view_exact AS CanViewExactLocation,
            CASE
                WHEN va.can_view_exact THEN ST_Y(e.exact_location_point::geometry)
                ELSE ST_Y(e.public_map_point::geometry)
            END AS Latitude,
            CASE
                WHEN va.can_view_exact THEN ST_X(e.exact_location_point::geometry)
                ELSE ST_X(e.public_map_point::geometry)
            END AS Longitude,
            e.host_composition AS HostComposition,
            e.min_members AS MinMembers,
            e.max_members AS MaxMembers,
            e.approved_members_count AS ApprovedMembersCount,
            e.duration_hours AS DurationHours,
            e.estimated_cost AS EstimatedCost,
            e.event_date_time_utc AS EventDateTimeUtc,
            e.join_deadline_utc AS JoinDeadlineUtc,
            e.join_criteria AS JoinCriteriaJson,
            e.views_count AS ViewsCount,
            e.lifecycle_status AS LifecycleStatus,
            e.moderation_status AS ModerationStatus,
            e.quorum_status AS QuorumStatus,
            e.tags AS Tags,
            e.media_asset_ids AS MediaAssetIds,
            e.created_at_utc AS CreatedAtUtc
        FROM ekip e
        INNER JOIN viewer_access va ON va.id = e.id
        INNER JOIN user_account u ON u.id = e.creator_id
        INNER JOIN user_profile p ON p.user_id = e.creator_id;
        """;

    private const string CityFeedSelectClause = """
        SELECT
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
            NULL::double precision AS DistanceMeters,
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
        FROM ekip e
        INNER JOIN user_account u ON u.id = e.creator_id
        INNER JOIN user_profile p ON p.user_id = e.creator_id
        WHERE e.city_id = @CityId
          AND e.is_deleted = FALSE
          AND e.lifecycle_status IN (@PublishedStatus, @FullStatus)
          AND e.moderation_status = @ApprovedModerationStatus
          AND e.join_deadline_utc > @UtcNow
        """;

    private const string CityFeedOrderLimitClause = """

        ORDER BY e.event_date_time_utc ASC, e.id ASC
        LIMIT @FetchLimit;
        """;

    private const string CityFeedFirstPageSql =
        CityFeedSelectClause + CityFeedOrderLimitClause;

    private const string CityFeedNextPageSql =
        CityFeedSelectClause +
        "\n  AND (e.event_date_time_utc, e.id) > (@CursorEventDateTimeUtc, @CursorId)" +
        CityFeedOrderLimitClause;

    private const string CityFeedByCategoryFirstPageSql =
        CityFeedSelectClause +
        "\n  AND e.category = @Category" +
        CityFeedOrderLimitClause;

    private const string CityFeedByCategoryNextPageSql =
        CityFeedSelectClause +
        "\n  AND e.category = @Category\n  AND (e.event_date_time_utc, e.id) > (@CursorEventDateTimeUtc, @CursorId)" +
        CityFeedOrderLimitClause;

    private const string SpatialFeedCtePrefix = """
        WITH spatial_matches AS (
            SELECT
                e.id,
                e.creator_id,
                u.username AS creator_username,
                p.avatar_asset_id AS creator_avatar_asset_id,
                e.title,
                e.category,
                e.sub_category,
                e.city_id,
                e.location_name,
                e.is_details_private,
                ST_Y(e.public_map_point::geometry) AS public_latitude,
                ST_X(e.public_map_point::geometry) AS public_longitude,
                ROUND(
                    ST_Distance(
                        e.public_map_point,
                        ST_SetSRID(ST_MakePoint(@ViewerLongitude, @ViewerLatitude), 4326)::geography
                    )::numeric,
                    3
                )::double precision AS distance_meters,
                e.host_composition,
                e.min_members,
                e.max_members,
                e.approved_members_count,
                e.duration_hours,
                e.estimated_cost,
                e.event_date_time_utc,
                e.join_deadline_utc,
                e.lifecycle_status,
                e.tags,
                e.media_asset_ids
            FROM ekip e
            INNER JOIN user_account u ON u.id = e.creator_id
            INNER JOIN user_profile p ON p.user_id = e.creator_id
            WHERE e.city_id = @CityId
              AND e.is_deleted = FALSE
              AND e.lifecycle_status IN (@PublishedStatus, @FullStatus)
              AND e.moderation_status = @ApprovedModerationStatus
              AND e.join_deadline_utc > @UtcNow
              AND ST_DWithin(
                    e.public_map_point,
                    ST_SetSRID(ST_MakePoint(@ViewerLongitude, @ViewerLatitude), 4326)::geography,
                    @RadiusMeters
                  )
        """;

    private const string SpatialFeedSelectSuffix = """

        )
        SELECT
            id AS Id,
            creator_id AS CreatorId,
            creator_username AS CreatorUsername,
            creator_avatar_asset_id AS CreatorAvatarAssetId,
            title AS Title,
            category AS Category,
            sub_category AS SubCategory,
            city_id AS CityId,
            location_name AS LocationName,
            is_details_private AS IsDetailsPrivate,
            public_latitude AS PublicLatitude,
            public_longitude AS PublicLongitude,
            distance_meters AS DistanceMeters,
            host_composition AS HostComposition,
            min_members AS MinMembers,
            max_members AS MaxMembers,
            approved_members_count AS ApprovedMembersCount,
            duration_hours AS DurationHours,
            estimated_cost AS EstimatedCost,
            event_date_time_utc AS EventDateTimeUtc,
            join_deadline_utc AS JoinDeadlineUtc,
            lifecycle_status AS LifecycleStatus,
            tags AS Tags,
            media_asset_ids AS MediaAssetIds
        FROM spatial_matches
        """;

    private const string SpatialFeedOrderLimitClause = """

        ORDER BY distance_meters ASC, id ASC
        LIMIT @FetchLimit;
        """;

    private const string SpatialFeedFirstPageSql =
        SpatialFeedCtePrefix + SpatialFeedSelectSuffix + SpatialFeedOrderLimitClause;

    private const string SpatialFeedNextPageSql =
        SpatialFeedCtePrefix + SpatialFeedSelectSuffix +
        "\nWHERE (distance_meters, id) > (@CursorDistanceMeters, @CursorId)" +
        SpatialFeedOrderLimitClause;

    private const string SpatialFeedByCategoryFirstPageSql =
        SpatialFeedCtePrefix + "\n      AND e.category = @Category" + SpatialFeedSelectSuffix + SpatialFeedOrderLimitClause;

    private const string SpatialFeedByCategoryNextPageSql =
        SpatialFeedCtePrefix + "\n      AND e.category = @Category" + SpatialFeedSelectSuffix +
        "\nWHERE (distance_meters, id) > (@CursorDistanceMeters, @CursorId)" +
        SpatialFeedOrderLimitClause;


    private const string UserEkipsSelectPrefix = """
        SELECT
            m.id AS MembershipId,
            e.id AS EkipId,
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
            e.moderation_status AS ModerationStatus,
            m.role AS MemberRole,
            m.attendance_status AS AttendanceStatus,
            e.tags AS Tags,
            e.media_asset_ids AS MediaAssetIds,
            m.created_at_utc AS JoinedAtUtc
        FROM ekip_member m
        INNER JOIN ekip e ON e.id = m.ekip_id
        INNER JOIN user_account u ON u.id = e.creator_id
        INNER JOIN user_profile p ON p.user_id = e.creator_id
        """;

    public async Task<CursorPagedResult<UserEkipItemDto>> GetUserEkipsAsync(
        Guid targetUserId,
        Guid? viewerUserId,
        EkipRole? roleFilter,
        EkipLifecycleStatus? lifecycleStatusFilter,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<UserEkipItemDto>.Empty;

        var isOwnerViewing = viewerUserId.HasValue && viewerUserId.Value == targetUserId;

        var conditions = new List<string>(7)
        {
            "m.user_id = @TargetUserId",
            "m.membership_status = @ActiveMembershipStatus",
            "e.is_deleted = FALSE"
        };

        var parameters = new DynamicParameters();
        parameters.Add("TargetUserId", targetUserId);
        parameters.Add("ActiveMembershipStatus", (int)EkipMembershipStatus.Active);
        parameters.Add("FetchLimit", pageSize + 1);

        if (!isOwnerViewing)
        {
            conditions.Add("e.moderation_status = @ApprovedModerationStatus");
            conditions.Add("e.lifecycle_status <> @WaitingHostCompanionsStatus");
            parameters.Add("ApprovedModerationStatus", (int)EkipModerationStatus.Approved);
            parameters.Add("WaitingHostCompanionsStatus", (int)EkipLifecycleStatus.WaitingHostCompanions);
        }

        if (roleFilter.HasValue)
        {
            conditions.Add("m.role = @RoleFilter");
            parameters.Add("RoleFilter", (int)roleFilter.Value);
        }

        if (lifecycleStatusFilter.HasValue)
        {
            conditions.Add("e.lifecycle_status = @LifecycleStatusFilter");
            parameters.Add("LifecycleStatusFilter", (int)lifecycleStatusFilter.Value);
        }

        if (cursorId.HasValue)
        {
            conditions.Add("m.id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        var sqlBuilder = new StringBuilder(UserEkipsSelectPrefix);
        sqlBuilder.Append("\nWHERE ");
        sqlBuilder.Append(string.Join("\n  AND ", conditions));
        sqlBuilder.Append("\nORDER BY m.id DESC\nLIMIT @FetchLimit;");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<UserEkipRow>(command);
        var items = rows.Select(r => new UserEkipItemDto(
            r.MembershipId,
            r.EkipId,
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
            (EkipComposition)r.HostComposition,
            r.MinMembers,
            r.MaxMembers,
            r.ApprovedMembersCount,
            r.DurationHours,
            r.EstimatedCost,
            r.EventDateTimeUtc,
            r.JoinDeadlineUtc,
            (EkipLifecycleStatus)r.LifecycleStatus,
            (EkipModerationStatus)r.ModerationStatus,
            (EkipRole)r.MemberRole,
            (AttendanceStatus)r.AttendanceStatus,
            r.Tags ?? [],
            r.MediaAssetIds is { Length: > 0 } ? r.MediaAssetIds[0] : null,
            r.JoinedAtUtc)).ToList();

        return CursorPagedResult<UserEkipItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.MembershipId));
    }

    private sealed class UserEkipRow
    {
        public Guid MembershipId { get; init; }
        public Guid EkipId { get; init; }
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
        public int ModerationStatus { get; init; }
        public int MemberRole { get; init; }
        public int AttendanceStatus { get; init; }
        public string[]? Tags { get; init; }
        public Guid[]? MediaAssetIds { get; init; }
        public DateTime JoinedAtUtc { get; init; }
    }

    public async Task<EkipDetailsDto?> GetDetailsByIdAsync(
        Guid ekipId,
        Guid? viewerUserId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetDetailsSql,
            new
            {
                EkipId = ekipId,
                ViewerUserId = viewerUserId,
                ActiveMembershipStatus = (int)EkipMembershipStatus.Active
            },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<EkipDetailsRow>(command);
        if (row is null)
            return null;

        var joinCriteria = JsonSerializer.Deserialize<EkipJoinCriteriaDto>(row.JoinCriteriaJson, JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize JoinCriteria for ekip '{row.Id}'.");

        return new EkipDetailsDto(
            row.Id,
            row.CreatorId,
            row.CreatorUsername,
            row.CreatorFirstName,
            row.CreatorLastName,
            row.CreatorAvatarAssetId,
            row.Title,
            row.Description,
            (EkipCategory)row.Category,
            row.SubCategory,
            row.CityId,
            row.LocationName,
            row.AddressDetail,
            row.IsDetailsPrivate,
            row.CanViewExactLocation,
            row.Latitude,
            row.Longitude,
            (EkipComposition)row.HostComposition,
            row.MinMembers,
            row.MaxMembers,
            row.ApprovedMembersCount,
            row.DurationHours,
            row.EstimatedCost,
            row.EventDateTimeUtc,
            row.JoinDeadlineUtc,
            joinCriteria,
            row.ViewsCount,
            (EkipLifecycleStatus)row.LifecycleStatus,
            (EkipModerationStatus)row.ModerationStatus,
            (QuorumStatus)row.QuorumStatus,
            row.Tags ?? [],
            row.MediaAssetIds ?? [],
            row.CreatedAtUtc);
    }

    public async Task<CursorPagedResult<EkipFeedItemDto>> GetFeedAsync(
        Guid cityId,
        EkipCategory? category,
        double? viewerLatitude,
        double? viewerLongitude,
        double? radiusMeters,
        DateTime utcNow,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var isSpatialQuery = viewerLatitude.HasValue && viewerLongitude.HasValue && radiusMeters.HasValue;

        if (isSpatialQuery)
        {
            return await ExecuteSpatialFeedAsync(
                cityId,
                category,
                viewerLatitude!.Value,
                viewerLongitude!.Value,
                radiusMeters!.Value,
                utcNow,
                cursor,
                pageSize,
                cancellationToken);
        }

        return await ExecuteCityFeedAsync(
            cityId,
            category,
            utcNow,
            cursor,
            pageSize,
            cancellationToken);
    }

    private async Task<CursorPagedResult<EkipFeedItemDto>> ExecuteCityFeedAsync(
        Guid cityId,
        EkipCategory? category,
        DateTime utcNow,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (!CursorCodec.TryDecodeComposite<EkipCityFeedCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<EkipFeedItemDto>.Empty;

        var sql = (category.HasValue, decodedCursor.HasValue) switch
        {
            (false, false) => CityFeedFirstPageSql,
            (false, true) => CityFeedNextPageSql,
            (true, false) => CityFeedByCategoryFirstPageSql,
            (true, true) => CityFeedByCategoryNextPageSql
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                CityId = cityId,
                PublishedStatus = (int)EkipLifecycleStatus.Published,
                FullStatus = (int)EkipLifecycleStatus.Full,
                ApprovedModerationStatus = (int)EkipModerationStatus.Approved,
                UtcNow = utcNow,
                Category = category.HasValue ? (int)category.Value : 0,
                CursorEventDateTimeUtc = decodedCursor.HasValue
                    ? DateTime.SpecifyKind(decodedCursor.Value.EventDateTimeUtc, DateTimeKind.Utc)
                    : DateTime.MinValue,
                CursorId = decodedCursor?.Id ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<EkipFeedRow>(command);
        var items = rows.Select(MapToFeedItemDto).ToList();

        return CursorPagedResult<EkipFeedItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new EkipCityFeedCursor(
                DateTime.SpecifyKind(item.EventDateTimeUtc, DateTimeKind.Utc),
                item.Id)));
    }

    private async Task<CursorPagedResult<EkipFeedItemDto>> ExecuteSpatialFeedAsync(
        Guid cityId,
        EkipCategory? category,
        double viewerLatitude,
        double viewerLongitude,
        double radiusMeters,
        DateTime utcNow,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (!CursorCodec.TryDecodeComposite<EkipSpatialFeedCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<EkipFeedItemDto>.Empty;

        var sql = (category.HasValue, decodedCursor.HasValue) switch
        {
            (false, false) => SpatialFeedFirstPageSql,
            (false, true) => SpatialFeedNextPageSql,
            (true, false) => SpatialFeedByCategoryFirstPageSql,
            (true, true) => SpatialFeedByCategoryNextPageSql
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                CityId = cityId,
                PublishedStatus = (int)EkipLifecycleStatus.Published,
                FullStatus = (int)EkipLifecycleStatus.Full,
                ApprovedModerationStatus = (int)EkipModerationStatus.Approved,
                UtcNow = utcNow,
                ViewerLatitude = viewerLatitude,
                ViewerLongitude = viewerLongitude,
                RadiusMeters = radiusMeters,
                Category = category.HasValue ? (int)category.Value : 0,
                CursorDistanceMeters = decodedCursor?.DistanceMeters ?? 0.0,
                CursorId = decodedCursor?.Id ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<EkipFeedRow>(command);
        var items = rows.Select(MapToFeedItemDto).ToList();

        return CursorPagedResult<EkipFeedItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new EkipSpatialFeedCursor(
                item.DistanceMeters ?? 0.0,
                item.Id)));
    }

    private static EkipFeedItemDto MapToFeedItemDto(EkipFeedRow r) =>
        new(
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
            r.DistanceMeters,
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
            r.MediaAssetIds is { Length: > 0 } ? r.MediaAssetIds[0] : null);

    private sealed class EkipDetailsRow
    {
        public Guid Id { get; init; }
        public Guid CreatorId { get; init; }
        public string CreatorUsername { get; init; } = null!;
        public string CreatorFirstName { get; init; } = null!;
        public string CreatorLastName { get; init; } = null!;
        public Guid? CreatorAvatarAssetId { get; init; }
        public string Title { get; init; } = null!;
        public string Description { get; init; } = null!;
        public int Category { get; init; }
        public string SubCategory { get; init; } = null!;
        public Guid CityId { get; init; }
        public string LocationName { get; init; } = null!;
        public string? AddressDetail { get; init; }
        public bool IsDetailsPrivate { get; init; }
        public bool CanViewExactLocation { get; init; }
        public double Latitude { get; init; }
        public double Longitude { get; init; }
        public int HostComposition { get; init; }
        public int MinMembers { get; init; }
        public int? MaxMembers { get; init; }
        public int ApprovedMembersCount { get; init; }
        public double DurationHours { get; init; }
        public decimal? EstimatedCost { get; init; }
        public DateTime EventDateTimeUtc { get; init; }
        public DateTime JoinDeadlineUtc { get; init; }
        public string JoinCriteriaJson { get; init; } = null!;
        public int ViewsCount { get; init; }
        public int LifecycleStatus { get; init; }
        public int ModerationStatus { get; init; }
        public int QuorumStatus { get; init; }
        public string[]? Tags { get; init; }
        public Guid[]? MediaAssetIds { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class EkipFeedRow
    {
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
        public double? DistanceMeters { get; init; }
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
    private const string GetEkipMembersAccessSql = """
        SELECT
            e.is_details_private AS IsDetailsPrivate,
            e.approved_members_count AS ApprovedMembersCount,
            e.max_members AS MaxMembers,
            (
                NOT e.is_details_private
                OR e.creator_id = @ViewerUserId
                OR EXISTS (
                    SELECT 1
                    FROM ekip_member m
                    WHERE m.ekip_id = e.id
                      AND m.user_id = @ViewerUserId
                      AND m.membership_status = @ActiveMembershipStatus
                )
            ) AS CanViewMembers
        FROM ekip e
        WHERE e.id = @EkipId
          AND e.is_deleted = FALSE
        LIMIT 1;
        """;

    private const string GetEkipMembersListPrefix = """
        SELECT
            m.id AS MembershipId,
            m.user_id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.avatar_asset_id AS AvatarAssetId,
            u.is_face_verified AS IsFaceVerified,
            u.is_national_id_verified AS IsNationalIdVerified,
            m.role AS Role,
            m.attendance_status AS AttendanceStatus,
            m.created_at_utc AS JoinedAtUtc
        FROM ekip_member m
        INNER JOIN user_account u ON u.id = m.user_id
        INNER JOIN user_profile p ON p.user_id = m.user_id
        WHERE m.ekip_id = @EkipId
          AND m.membership_status = @ActiveMembershipStatus
          AND u.is_deleted = FALSE
        """;

    private const string GetEkipHostAccessSql = """
        SELECT (creator_id = @ViewerUserId) AS IsHost
        FROM ekip
        WHERE id = @EkipId
          AND is_deleted = FALSE
        LIMIT 1;
        """;

    private const string GetEkipApplicationsSelectPrefix = """
        SELECT
            a.id AS ApplicationId,
            a.ekip_id AS EkipId,
            a.applicant_id AS ApplicantId,
            u.username AS ApplicantUsername,
            p.first_name AS ApplicantFirstName,
            p.last_name AS ApplicantLastName,
            p.avatar_asset_id AS ApplicantAvatarAssetId,
            u.is_face_verified AS ApplicantIsFaceVerified,
            COALESCE(g.current_level, 1) AS ApplicantLevel,
            COALESCE(g.public_score, 0) AS ApplicantPublicScore,
            a.join_type AS JoinType,
            a.intro_note AS IntroNote,
            a.application_status AS Status,
            comp.companion_ids AS CompanionUserIds,
            a.created_at_utc AS CreatedAtUtc,
            a.updated_at_utc AS UpdatedAtUtc
        FROM ekip_application a
        INNER JOIN user_account u ON u.id = a.applicant_id
        INNER JOIN user_profile p ON p.user_id = a.applicant_id
        LEFT JOIN user_gamification_summary g ON g.user_id = a.applicant_id
        LEFT JOIN LATERAL (
            SELECT COALESCE(ARRAY_AGG(ac.companion_user_id ORDER BY ac.id), '{}'::uuid[]) AS companion_ids
            FROM application_companion ac
            WHERE ac.ekip_application_id = a.id
        ) comp ON TRUE
        WHERE a.ekip_id = @EkipId
          AND a.is_deleted = FALSE
        """;

    private const string GetMyEkipApplicationsSelectPrefix = """
        SELECT
            a.id AS ApplicationId,
            a.ekip_id AS EkipId,
            e.title AS EkipTitle,
            e.media_asset_ids AS EkipMediaAssetIds,
            e.location_name AS EkipLocationName,
            e.event_date_time_utc AS EkipEventDateTimeUtc,
            e.lifecycle_status AS EkipLifecycleStatus,
            a.join_type AS JoinType,
            a.intro_note AS IntroNote,
            a.application_status AS Status,
            comp.companion_ids AS CompanionUserIds,
            a.created_at_utc AS CreatedAtUtc,
            a.updated_at_utc AS UpdatedAtUtc
        FROM ekip_application a
        INNER JOIN ekip e ON e.id = a.ekip_id
        LEFT JOIN LATERAL (
            SELECT COALESCE(ARRAY_AGG(ac.companion_user_id ORDER BY ac.id), '{}'::uuid[]) AS companion_ids
            FROM application_companion ac
            WHERE ac.ekip_application_id = a.id
        ) comp ON TRUE
        WHERE a.applicant_id = @ApplicantUserId
          AND a.is_deleted = FALSE
          AND e.is_deleted = FALSE
        """;

    public async Task<EkipMembersResultDto?> GetEkipMembersAsync(
        Guid ekipId,
        Guid viewerUserId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
        {
            return new EkipMembersResultDto(
                IsDetailsPrivate: false,
                CanViewMembers: false,
                ApprovedMembersCount: 0,
                MaxMembers: null,
                Members: CursorPagedResult<EkipMemberItemDto>.Empty);
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var access = await connection.QuerySingleOrDefaultAsync<EkipMembersAccessRow>(new CommandDefinition(
            GetEkipMembersAccessSql,
            new
            {
                EkipId = ekipId,
                ViewerUserId = viewerUserId,
                ActiveMembershipStatus = (int)EkipMembershipStatus.Active
            },
            cancellationToken: cancellationToken));

        if (access is null)
            return null;

        if (!access.CanViewMembers)
        {
            return new EkipMembersResultDto(
                access.IsDetailsPrivate,
                CanViewMembers: false,
                access.ApprovedMembersCount,
                access.MaxMembers,
                CursorPagedResult<EkipMemberItemDto>.Empty);
        }

        var sqlBuilder = new StringBuilder(GetEkipMembersListPrefix);
        var parameters = new DynamicParameters();
        parameters.Add("EkipId", ekipId);
        parameters.Add("ActiveMembershipStatus", (int)EkipMembershipStatus.Active);
        parameters.Add("FetchLimit", pageSize + 1);

        if (cursorId.HasValue)
        {
            sqlBuilder.Append("\n  AND m.id > @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        sqlBuilder.Append("\nORDER BY m.id ASC\nLIMIT @FetchLimit;");

        var rows = await connection.QueryAsync<EkipMemberRow>(new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken));

        var items = rows.Select(r => new EkipMemberItemDto(
            r.MembershipId,
            r.UserId,
            r.Username,
            r.FirstName,
            r.LastName,
            r.AvatarAssetId,
            r.IsFaceVerified,
            r.IsNationalIdVerified,
            (EkipRole)r.Role,
            (AttendanceStatus)r.AttendanceStatus,
            r.JoinedAtUtc)).ToList();

        var page = CursorPagedResult<EkipMemberItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.MembershipId));

        return new EkipMembersResultDto(
            access.IsDetailsPrivate,
            CanViewMembers: true,
            access.ApprovedMembersCount,
            access.MaxMembers,
            page);
    }

    public async Task<(bool EkipExists, bool IsHost, CursorPagedResult<EkipApplicationItemDto> Page)> GetEkipApplicationsAsync(
        Guid ekipId,
        Guid viewerUserId,
        EkipApplicationStatus? statusFilter,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return (true, true, CursorPagedResult<EkipApplicationItemDto>.Empty);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var isHost = await connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(
            GetEkipHostAccessSql,
            new { EkipId = ekipId, ViewerUserId = viewerUserId },
            cancellationToken: cancellationToken));

        if (!isHost.HasValue)
            return (false, false, CursorPagedResult<EkipApplicationItemDto>.Empty);

        if (!isHost.Value)
            return (true, false, CursorPagedResult<EkipApplicationItemDto>.Empty);

        var sqlBuilder = new StringBuilder(GetEkipApplicationsSelectPrefix);
        var parameters = new DynamicParameters();
        parameters.Add("EkipId", ekipId);
        parameters.Add("FetchLimit", pageSize + 1);

        if (statusFilter.HasValue)
        {
            sqlBuilder.Append("\n  AND a.application_status = @StatusFilter");
            parameters.Add("StatusFilter", (int)statusFilter.Value);
        }

        if (cursorId.HasValue)
        {
            sqlBuilder.Append("\n  AND a.id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        sqlBuilder.Append("\nORDER BY a.id DESC\nLIMIT @FetchLimit;");

        var rows = await connection.QueryAsync<EkipApplicationRow>(new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken));

        var items = rows.Select(r =>
        {
            var companions = r.CompanionUserIds ?? [];
            return new EkipApplicationItemDto(
                r.ApplicationId,
                r.EkipId,
                r.ApplicantId,
                r.ApplicantUsername,
                r.ApplicantFirstName,
                r.ApplicantLastName,
                r.ApplicantAvatarAssetId,
                r.ApplicantIsFaceVerified,
                r.ApplicantLevel,
                r.ApplicantPublicScore,
                (EkipComposition)r.JoinType,
                PartySize: companions.Length + 1,
                r.IntroNote,
                (EkipApplicationStatus)r.Status,
                companions,
                r.CreatedAtUtc,
                r.UpdatedAtUtc);
        }).ToList();

        var page = CursorPagedResult<EkipApplicationItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.ApplicationId));

        return (true, true, page);
    }

    public async Task<CursorPagedResult<MyEkipApplicationItemDto>> GetMyEkipApplicationsAsync(
        Guid applicantUserId,
        EkipApplicationStatus? statusFilter,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<MyEkipApplicationItemDto>.Empty;

        var sqlBuilder = new StringBuilder(GetMyEkipApplicationsSelectPrefix);
        var parameters = new DynamicParameters();
        parameters.Add("ApplicantUserId", applicantUserId);
        parameters.Add("FetchLimit", pageSize + 1);

        if (statusFilter.HasValue)
        {
            sqlBuilder.Append("\n  AND a.application_status = @StatusFilter");
            parameters.Add("StatusFilter", (int)statusFilter.Value);
        }

        if (cursorId.HasValue)
        {
            sqlBuilder.Append("\n  AND a.id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        sqlBuilder.Append("\nORDER BY a.id DESC\nLIMIT @FetchLimit;");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<MyEkipApplicationRow>(new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken));

        var items = rows.Select(r =>
        {
            var companions = r.CompanionUserIds ?? [];
            return new MyEkipApplicationItemDto(
                r.ApplicationId,
                r.EkipId,
                r.EkipTitle,
                r.EkipMediaAssetIds is { Length: > 0 } ? r.EkipMediaAssetIds[0] : null,
                r.EkipLocationName,
                r.EkipEventDateTimeUtc,
                (EkipLifecycleStatus)r.EkipLifecycleStatus,
                (EkipComposition)r.JoinType,
                PartySize: companions.Length + 1,
                r.IntroNote,
                (EkipApplicationStatus)r.Status,
                companions,
                r.CreatedAtUtc,
                r.UpdatedAtUtc);
        }).ToList();

        return CursorPagedResult<MyEkipApplicationItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.ApplicationId));
    }

    private sealed class EkipMembersAccessRow
    {
        public bool IsDetailsPrivate { get; init; }
        public int ApprovedMembersCount { get; init; }
        public int? MaxMembers { get; init; }
        public bool CanViewMembers { get; init; }
    }

    private sealed class EkipMemberRow
    {
        public Guid MembershipId { get; init; }
        public Guid UserId { get; init; }
        public string Username { get; init; } = null!;
        public string FirstName { get; init; } = null!;
        public string LastName { get; init; } = null!;
        public Guid? AvatarAssetId { get; init; }
        public bool IsFaceVerified { get; init; }
        public bool IsNationalIdVerified { get; init; }
        public int Role { get; init; }
        public int AttendanceStatus { get; init; }
        public DateTime JoinedAtUtc { get; init; }
    }

    private sealed class EkipApplicationRow
    {
        public Guid ApplicationId { get; init; }
        public Guid EkipId { get; init; }
        public Guid ApplicantId { get; init; }
        public string ApplicantUsername { get; init; } = null!;
        public string ApplicantFirstName { get; init; } = null!;
        public string ApplicantLastName { get; init; } = null!;
        public Guid? ApplicantAvatarAssetId { get; init; }
        public bool ApplicantIsFaceVerified { get; init; }
        public int ApplicantLevel { get; init; }
        public decimal ApplicantPublicScore { get; init; }
        public int JoinType { get; init; }
        public string IntroNote { get; init; } = null!;
        public int Status { get; init; }
        public Guid[]? CompanionUserIds { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime? UpdatedAtUtc { get; init; }
    }

    private sealed class MyEkipApplicationRow
    {
        public Guid ApplicationId { get; init; }
        public Guid EkipId { get; init; }
        public string EkipTitle { get; init; } = null!;
        public Guid[]? EkipMediaAssetIds { get; init; }
        public string EkipLocationName { get; init; } = null!;
        public DateTime EkipEventDateTimeUtc { get; init; }
        public int EkipLifecycleStatus { get; init; }
        public int JoinType { get; init; }
        public string IntroNote { get; init; } = null!;
        public int Status { get; init; }
        public Guid[]? CompanionUserIds { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime? UpdatedAtUtc { get; init; }
    }
}