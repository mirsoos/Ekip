using System.Text.Json;
using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.ValueObjects.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Policies;

namespace Ekip.Persistence.Queries.User;

internal sealed class UserQueries(ISqlConnectionFactory connectionFactory) : IUserQueries
{
    private static readonly int DefaultNextLevelXp = ReputationPolicy.GetNextLevelXp(1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM user_account WHERE username = @Username)",
            new { Username = username.Value }, cancellationToken: cancellationToken));
    }

    public async Task<UserAccountQueryDto?> GetAccountQueryByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT email AS Email, phone_number AS PhoneNumber,
                   has_completed_tour AS HasCompletedTour, two_factor_enabled AS TwoFactorEnabled
            FROM user_account WHERE id = @UserId
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<UserAccountQueryDto>(
            new CommandDefinition(sql, new { UserId = userId }, cancellationToken: cancellationToken));
    }

    private const string GetProfileByIdSql = """
        SELECT
            u.id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.user_gender AS UserGender,
            p.birth_date AS BirthDate,
            p.city_id AS CityId,
            c.native_name AS CityName,
            p.avatar_asset_id AS AvatarAssetId,
            p.banner_asset_id AS BannerAssetId,
            p.bio AS Bio,
            p.job_title AS JobTitle,
            p.mbti_types AS MbtiTypes,
            p.mood_widget AS MoodWidgetJson,
            p.social_links AS SocialLinksJson,
            p.interests AS Interests,
            u.is_face_verified AS IsFaceVerified,
            u.is_national_id_verified AS IsNationalIdVerified,
            p.is_searchable AS IsSearchable,
            p.show_contacts AS ShowContacts,
            p.show_last_seen AS ShowLastSeen,
            p.last_seen_at_utc AS LastSeenAtUtc,
            COALESCE(g.total_xp, 0) AS TotalXp,
            COALESCE(g.current_level, 1) AS CurrentLevel,
            COALESCE(g.next_level_xp, @DefaultNextLevelXp) AS NextLevelXp,
            COALESCE(g.public_score, 0) AS PublicScore,
            COALESCE(g.ratings_count, 0) AS RatingsCount,
            p.created_at_utc AS CreatedAtUtc
        FROM user_account u
        INNER JOIN user_profile p ON p.user_id = u.id
        LEFT JOIN city c ON c.id = p.city_id
            LEFT JOIN user_gamification_summary g ON g.user_id = u.id
        WHERE u.id = @UserId AND u.is_deleted = false;
        """;

    private const string GetLinkedOAuthProvidersSql = """
        SELECT
            (password_hash IS NOT NULL) AS HasPassword,
            oauth_providers::text AS OAuthProvidersJson
        FROM user_account
        WHERE id = @UserId
          AND is_deleted = FALSE
        LIMIT 1;
        """;

    public async Task<LinkedOAuthProvidersResultDto?> GetLinkedOAuthProvidersAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetLinkedOAuthProvidersSql,
            new { UserId = userId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<LinkedOAuthRow>(command);
        if (row is null)
            return null;

        var providers = string.IsNullOrWhiteSpace(row.OAuthProvidersJson)
            ? []
            : JsonSerializer.Deserialize<List<LinkedOAuthProviderDto>>(row.OAuthProvidersJson, JsonOptions) ?? [];

        return new LinkedOAuthProvidersResultDto(row.HasPassword, providers);
    }

    private sealed class LinkedOAuthRow
    {
        public bool HasPassword { get; init; }
        public string? OAuthProvidersJson { get; init; }
    }

    public async Task<UserProfileDto?> GetProfileByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetProfileByIdSql,
            new { UserId = userId, DefaultNextLevelXp },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<UserProfileRow>(command);
        if (row is null)
            return null;

        var moodWidget = string.IsNullOrWhiteSpace(row.MoodWidgetJson)
            ? null
            : JsonSerializer.Deserialize<MoodWidgetDto>(row.MoodWidgetJson, JsonOptions);

        var socialLinks = string.IsNullOrWhiteSpace(row.SocialLinksJson)
            ? []
            : JsonSerializer.Deserialize<List<SocialLinkDto>>(row.SocialLinksJson, JsonOptions) ?? [];

        var birthDate = row.BirthDate switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            _ => DateOnly.MinValue
        };

        return new UserProfileDto(
            row.UserId,
            row.Username,
            row.FirstName,
            row.LastName,
            (Gender)row.UserGender,
            birthDate,
            row.CityId,
            row.AvatarAssetId,
            row.BannerAssetId,
            row.Bio,
            row.JobTitle,
            row.MbtiTypes.HasValue ? (PersonalMbtiTypes)row.MbtiTypes.Value : null,
            moodWidget,
            socialLinks,
            row.Interests ?? [],
            row.IsFaceVerified,
            row.IsNationalIdVerified,
            row.IsSearchable,
            row.ShowContacts,
            row.ShowLastSeen,
            row.LastSeenAtUtc,
            row.TotalXp,
            row.CurrentLevel,
            row.NextLevelXp,
            row.PublicScore,
            row.RatingsCount,
            row.CreatedAtUtc, row.CityName);
    }

    private const string GetRelationStatusSql = """
        SELECT
            requester_id AS RequesterId,
            receiver_id AS ReceiverId,
            status AS Status
        FROM user_relation
        WHERE pair_user_a = LEAST(@ViewerUserId, @TargetUserId)
          AND pair_user_b = GREATEST(@ViewerUserId, @TargetUserId)
        LIMIT 1;
        """;

    public async Task<ViewerRelationStatus> GetRelationStatusAsync(
        Guid viewerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        if (viewerUserId == targetUserId)
            return ViewerRelationStatus.Self;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetRelationStatusSql,
            new { ViewerUserId = viewerUserId, TargetUserId = targetUserId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<RelationStatusRow>(command);
        if (row is null)
            return ViewerRelationStatus.None;

        var isViewerRequester = row.RequesterId == viewerUserId;
        return (UserRelationStatus)row.Status switch
        {
            UserRelationStatus.Accepted => ViewerRelationStatus.Friends,
            UserRelationStatus.Pending => isViewerRequester
                ? ViewerRelationStatus.PendingOutgoing
                : ViewerRelationStatus.PendingIncoming,
            UserRelationStatus.Blocked => isViewerRequester
                ? ViewerRelationStatus.BlockedByMe
                : ViewerRelationStatus.BlockedByTarget,
            _ => ViewerRelationStatus.None
        };
    }

    private const string GetUserFriendsSql = """
        SELECT
            sub.relation_id AS RelationId,
            u.id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.avatar_asset_id AS AvatarAssetId,
            u.is_face_verified AS IsFaceVerified,
            u.is_national_id_verified AS IsNationalIdVerified,
            sub.event_at_utc AS EventAtUtc
        FROM (
            (
                SELECT
                    r.id AS relation_id,
                    r.receiver_id AS friend_id,
                    COALESCE(r.updated_at_utc, r.created_at_utc) AS event_at_utc
                FROM user_relation r
                WHERE r.requester_id = @TargetUserId
                  AND r.status = @AcceptedStatus
                  AND (CAST(@CursorTimestamp AS timestamptz) IS NULL OR (
                        COALESCE(r.updated_at_utc, r.created_at_utc) < CAST(@CursorTimestamp AS timestamptz)
                        OR (COALESCE(r.updated_at_utc, r.created_at_utc) = CAST(@CursorTimestamp AS timestamptz) AND r.id < CAST(@CursorId AS uuid))
                      ))
                ORDER BY COALESCE(r.updated_at_utc, r.created_at_utc) DESC, r.id DESC
            )
            UNION ALL
            (
                SELECT
                    r.id AS relation_id,
                    r.requester_id AS friend_id,
                    COALESCE(r.updated_at_utc, r.created_at_utc) AS event_at_utc
                FROM user_relation r
                WHERE r.receiver_id = @TargetUserId
                  AND r.status = @AcceptedStatus
                  AND (CAST(@CursorTimestamp AS timestamptz) IS NULL OR (
                        COALESCE(r.updated_at_utc, r.created_at_utc) < CAST(@CursorTimestamp AS timestamptz)
                        OR (COALESCE(r.updated_at_utc, r.created_at_utc) = CAST(@CursorTimestamp AS timestamptz) AND r.id < CAST(@CursorId AS uuid))
                      ))
                ORDER BY COALESCE(r.updated_at_utc, r.created_at_utc) DESC, r.id DESC
            )
        ) sub
        INNER JOIN user_account u ON u.id = sub.friend_id
        INNER JOIN user_profile p ON p.user_id = u.id
        WHERE u.is_deleted = false
          AND (CAST(@SearchPattern AS text) IS NULL OR (
                u.username ILIKE CAST(@SearchPattern AS text)
                OR p.first_name ILIKE CAST(@SearchPattern AS text)
                OR p.last_name ILIKE CAST(@SearchPattern AS text)
              ))
        ORDER BY sub.event_at_utc DESC, sub.relation_id DESC
        LIMIT @FetchLimit;
        """;

    private const string GetPendingIncomingRequestsSql = """
        SELECT
            r.id AS RelationId,
            u.id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.avatar_asset_id AS AvatarAssetId,
            u.is_face_verified AS IsFaceVerified,
            u.is_national_id_verified AS IsNationalIdVerified,
            COALESCE(r.updated_at_utc, r.created_at_utc) AS EventAtUtc
        FROM user_relation r
        INNER JOIN user_account u ON u.id = r.requester_id
        INNER JOIN user_profile p ON p.user_id = u.id
        WHERE r.receiver_id = @UserId
          AND r.status = @PendingStatus
          AND u.is_deleted = false
          AND (CAST(@CursorTimestamp AS timestamptz) IS NULL OR (
                COALESCE(r.updated_at_utc, r.created_at_utc) < CAST(@CursorTimestamp AS timestamptz)
                OR (COALESCE(r.updated_at_utc, r.created_at_utc) = CAST(@CursorTimestamp AS timestamptz) AND r.id < CAST(@CursorId AS uuid))
              ))
        ORDER BY COALESCE(r.updated_at_utc, r.created_at_utc) DESC, r.id DESC
        LIMIT @FetchLimit;
        """;

    private const string GetPendingOutgoingRequestsSql = """
        SELECT
            r.id AS RelationId,
            u.id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.avatar_asset_id AS AvatarAssetId,
            u.is_face_verified AS IsFaceVerified,
            u.is_national_id_verified AS IsNationalIdVerified,
            COALESCE(r.updated_at_utc, r.created_at_utc) AS EventAtUtc
        FROM user_relation r
        INNER JOIN user_account u ON u.id = r.receiver_id
        INNER JOIN user_profile p ON p.user_id = u.id
        WHERE r.requester_id = @UserId
          AND r.status = @PendingStatus
          AND u.is_deleted = false
          AND (CAST(@CursorTimestamp AS timestamptz) IS NULL OR (
                COALESCE(r.updated_at_utc, r.created_at_utc) < CAST(@CursorTimestamp AS timestamptz)
                OR (COALESCE(r.updated_at_utc, r.created_at_utc) = CAST(@CursorTimestamp AS timestamptz) AND r.id < CAST(@CursorId AS uuid))
              ))
        ORDER BY COALESCE(r.updated_at_utc, r.created_at_utc) DESC, r.id DESC
        LIMIT @FetchLimit;
        """;

    public async Task<CursorPagedResult<FriendListItemDto>> GetUserFriendsAsync(
        Guid targetUserId,
        string? search,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<RelationCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<FriendListItemDto>.Empty;

        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? null
            : $"%{EscapeLikePattern(search.Trim())}%";

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetUserFriendsSql,
            new
            {
                TargetUserId = targetUserId,
                AcceptedStatus = (int)UserRelationStatus.Accepted,
                SearchPattern = normalizedSearch,
                CursorTimestamp = decodedCursor?.TimestampUtc,
                CursorId = decodedCursor?.Id,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<UserRelationListRow>(command);

        var items = rows
            .Select(r => new FriendListItemDto(
                r.RelationId,
                r.UserId,
                r.Username,
                r.FirstName,
                r.LastName,
                r.AvatarAssetId,
                r.IsFaceVerified,
                r.IsNationalIdVerified,
                r.EventAtUtc))
            .ToList();

        return CursorPagedResult<FriendListItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new RelationCursor(item.FriendsSinceUtc, item.RelationId)));
    }

    public async Task<CursorPagedResult<FriendRequestItemDto>> GetPendingFriendRequestsAsync(
        Guid userId,
        FriendRequestDirection direction,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<RelationCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<FriendRequestItemDto>.Empty;

        var sql = direction == FriendRequestDirection.Outgoing
            ? GetPendingOutgoingRequestsSql
            : GetPendingIncomingRequestsSql;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                PendingStatus = (int)UserRelationStatus.Pending,
                CursorTimestamp = decodedCursor?.TimestampUtc,
                CursorId = decodedCursor?.Id,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<UserRelationListRow>(command);

        var items = rows
            .Select(r => new FriendRequestItemDto(
                r.RelationId,
                r.UserId,
                r.Username,
                r.FirstName,
                r.LastName,
                r.AvatarAssetId,
                r.IsFaceVerified,
                r.IsNationalIdVerified,
                r.EventAtUtc))
            .ToList();

        return CursorPagedResult<FriendRequestItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new RelationCursor(item.RequestedAtUtc, item.RelationId)));
    }

    private const int MinUsernameSearchLength = 3;

    private const string SearchUsersSql = """
        SELECT
            u.id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.avatar_asset_id AS AvatarAssetId,
            u.is_face_verified AS IsFaceVerified,
            u.is_national_id_verified AS IsNationalIdVerified,
            COALESCE(g.current_level, 1) AS CurrentLevel
        FROM user_account u
        INNER JOIN user_profile p ON p.user_id = u.id
        LEFT JOIN user_gamification_summary g ON g.user_id = u.id
        WHERE u.is_deleted = FALSE
          AND u.id <> @ViewerUserId
          AND p.is_searchable = TRUE
          AND u.username ILIKE @PrefixPattern
          AND NOT EXISTS (
              SELECT 1
              FROM user_relation r
              WHERE r.pair_user_a = LEAST(u.id, @ViewerUserId)
                AND r.pair_user_b = GREATEST(u.id, @ViewerUserId)
                AND r.status = @BlockedStatus
          )
          AND (CAST(@CursorUsername AS text) IS NULL OR (
                u.username > CAST(@CursorUsername AS text)
                OR (u.username = CAST(@CursorUsername AS text) AND u.id > CAST(@CursorId AS uuid))
              ))
        ORDER BY u.username ASC, u.id ASC
        LIMIT @FetchLimit;
        """;

    public async Task<CursorPagedResult<SearchUserItemDto>> SearchUsersAsync(
        Guid viewerUserId,
        string usernameQuery,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalized = usernameQuery?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length < MinUsernameSearchLength)
            return CursorPagedResult<SearchUserItemDto>.Empty;

        if (!CursorCodec.TryDecodeComposite<UserSearchCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<SearchUserItemDto>.Empty;

        var prefixPattern = $"{EscapeLikePattern(normalized)}%";

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<SearchUserRow>(new CommandDefinition(
            SearchUsersSql,
            new
            {
                ViewerUserId = viewerUserId,
                PrefixPattern = prefixPattern,
                BlockedStatus = (int)UserRelationStatus.Blocked,
                CursorUsername = decodedCursor?.Username,
                CursorId = decodedCursor?.UserId,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken));

        var items = rows.Select(r => new SearchUserItemDto(
            r.UserId,
            r.Username,
            r.FirstName,
            r.LastName,
            r.AvatarAssetId,
            r.IsFaceVerified,
            r.IsNationalIdVerified,
            r.CurrentLevel)).ToList();

        return CursorPagedResult<SearchUserItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new UserSearchCursor(item.Username, item.UserId)));
    }

    private const string GetFaceVerificationStatusSql = """
        SELECT
            u.is_face_verified AS IsFaceVerified,
            u.verified_face_asset_id AS VerifiedFaceAssetId,
            a.id AS AttemptId,
            a.avatar_asset_id AS AvatarAssetId,
            a.selfie_asset_id AS SelfieAssetId,
            a.is_avatar_re_verification AS IsAvatarReVerification,
            a.status AS Status,
            a.similarity_score AS SimilarityScore,
            a.liveness_score AS LivenessScore,
            a.failure_reason AS FailureReason,
            a.created_at_utc AS CreatedAtUtc,
            a.processed_at_utc AS ProcessedAtUtc
        FROM user_account u
        LEFT JOIN LATERAL (
            SELECT
                f.id,
                f.avatar_asset_id,
                f.selfie_asset_id,
                f.is_avatar_re_verification,
                f.status,
                f.similarity_score,
                f.liveness_score,
                f.failure_reason,
                f.created_at_utc,
                f.processed_at_utc
            FROM face_verification_attempt f
            WHERE f.user_id = u.id
            ORDER BY f.id DESC
            LIMIT 1
        ) a ON TRUE
        WHERE u.id = @UserId
          AND u.is_deleted = FALSE
        LIMIT 1;
        """;

    public async Task<FaceVerificationStatusResultDto?> GetFaceVerificationStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<FaceVerificationStatusRow>(new CommandDefinition(
            GetFaceVerificationStatusSql,
            new { UserId = userId },
            cancellationToken: cancellationToken));

        if (row is null)
            return null;

        FaceVerificationAttemptDto? attempt = null;
        if (row.AttemptId.HasValue && row.AvatarAssetId.HasValue && row.SelfieAssetId.HasValue && row.Status.HasValue && row.CreatedAtUtc.HasValue)
        {
            attempt = new FaceVerificationAttemptDto(
                row.AttemptId.Value,
                row.AvatarAssetId.Value,
                row.SelfieAssetId.Value,
                row.IsAvatarReVerification ?? false,
                (FaceVerificationStatus)row.Status.Value,
                row.SimilarityScore,
                row.LivenessScore,
                row.FailureReason,
                row.CreatedAtUtc.Value,
                row.ProcessedAtUtc);
        }

        return new FaceVerificationStatusResultDto(
            row.IsFaceVerified,
            row.VerifiedFaceAssetId,
            attempt);
    }

    private const string GetBlockedUsersSql = """
        SELECT
            r.id AS RelationId,
            u.id AS UserId,
            u.username AS Username,
            p.first_name AS FirstName,
            p.last_name AS LastName,
            p.avatar_asset_id AS AvatarAssetId,
            COALESCE(r.updated_at_utc, r.created_at_utc) AS EventAtUtc
        FROM user_relation r
        INNER JOIN user_account u ON u.id = r.receiver_id
        INNER JOIN user_profile p ON p.user_id = u.id
        WHERE r.requester_id = @BlockerUserId
          AND r.status = @BlockedStatus
          AND u.is_deleted = false
          AND (CAST(@CursorTimestamp AS timestamptz) IS NULL OR (
                COALESCE(r.updated_at_utc, r.created_at_utc) < CAST(@CursorTimestamp AS timestamptz)
                OR (COALESCE(r.updated_at_utc, r.created_at_utc) = CAST(@CursorTimestamp AS timestamptz) AND r.id < CAST(@CursorId AS uuid))
              ))
        ORDER BY COALESCE(r.updated_at_utc, r.created_at_utc) DESC, r.id DESC
        LIMIT @FetchLimit;
        """;

    public async Task<CursorPagedResult<BlockedUserItemDto>> GetBlockedUsersAsync(
        Guid blockerUserId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<RelationCursor>(cursor, out var decodedCursor))
            return CursorPagedResult<BlockedUserItemDto>.Empty;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<BlockedUserRow>(new CommandDefinition(
            GetBlockedUsersSql,
            new
            {
                BlockerUserId = blockerUserId,
                BlockedStatus = (int)UserRelationStatus.Blocked,
                CursorTimestamp = decodedCursor?.TimestampUtc,
                CursorId = decodedCursor?.Id,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken));

        var items = rows.Select(r => new BlockedUserItemDto(
            r.RelationId,
            r.UserId,
            r.Username,
            r.FirstName,
            r.LastName,
            r.AvatarAssetId,
            r.EventAtUtc)).ToList();

        return CursorPagedResult<BlockedUserItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new RelationCursor(item.BlockedAtUtc, item.RelationId)));
    }

    private const string GetMyAccountOverviewSql = """
        SELECT
            id AS UserId,
            username AS Username,
            email AS Email,
            phone_number AS PhoneNumber,
            (password_hash IS NOT NULL) AS HasPassword,
            two_factor_enabled AS TwoFactorEnabled,
            is_face_verified AS IsFaceVerified,
            is_national_id_verified AS IsNationalIdVerified,
            has_completed_tour AS HasCompletedTour,
            account_status AS AccountStatus,
            created_at_utc AS CreatedAtUtc
        FROM user_account
        WHERE id = @UserId
          AND is_deleted = FALSE
        LIMIT 1;
        """;

    public async Task<MyAccountOverviewDto?> GetMyAccountOverviewAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<MyAccountOverviewRow>(new CommandDefinition(
            GetMyAccountOverviewSql,
            new { UserId = userId },
            cancellationToken: cancellationToken));

        return row is null
            ? null
            : new MyAccountOverviewDto(
                row.UserId,
                row.Username,
                row.Email,
                row.PhoneNumber,
                row.HasPassword,
                row.TwoFactorEnabled,
                row.IsFaceVerified,
                row.IsNationalIdVerified,
                row.HasCompletedTour,
                (UserAccountStatus)row.AccountStatus,
                row.CreatedAtUtc);
    }

    private sealed class MyAccountOverviewRow
    {
        public Guid UserId { get; init; }
        public string Username { get; init; } = null!;
        public string? Email { get; init; }
        public string? PhoneNumber { get; init; }
        public bool HasPassword { get; init; }
        public bool TwoFactorEnabled { get; init; }
        public bool IsFaceVerified { get; init; }
        public bool IsNationalIdVerified { get; init; }
        public bool HasCompletedTour { get; init; }
        public int AccountStatus { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class BlockedUserRow
    {
        public Guid RelationId { get; init; }
        public Guid UserId { get; init; }
        public string Username { get; init; } = null!;
        public string FirstName { get; init; } = null!;
        public string LastName { get; init; } = null!;
        public Guid? AvatarAssetId { get; init; }
        public DateTime EventAtUtc { get; init; }
    }


    private sealed class FaceVerificationStatusRow
    {
        public bool IsFaceVerified { get; init; }
        public Guid? VerifiedFaceAssetId { get; init; }
        public Guid? AttemptId { get; init; }
        public Guid? AvatarAssetId { get; init; }
        public Guid? SelfieAssetId { get; init; }
        public bool? IsAvatarReVerification { get; init; }
        public int? Status { get; init; }
        public decimal? SimilarityScore { get; init; }
        public decimal? LivenessScore { get; init; }
        public string? FailureReason { get; init; }
        public DateTime? CreatedAtUtc { get; init; }
        public DateTime? ProcessedAtUtc { get; init; }
    }

    private sealed class SearchUserRow
    {
        public Guid UserId { get; init; }
        public string Username { get; init; } = null!;
        public string FirstName { get; init; } = null!;
        public string LastName { get; init; } = null!;
        public Guid? AvatarAssetId { get; init; }
        public bool IsFaceVerified { get; init; }
        public bool IsNationalIdVerified { get; init; }
        public int CurrentLevel { get; init; }
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private readonly record struct RelationCursor(DateTime TimestampUtc, Guid Id);

    private sealed class UserRelationListRow
    {
        public Guid RelationId { get; init; }
        public Guid UserId { get; init; }
        public string Username { get; init; } = null!;
        public string FirstName { get; init; } = null!;
        public string LastName { get; init; } = null!;
        public Guid? AvatarAssetId { get; init; }
        public bool IsFaceVerified { get; init; }
        public bool IsNationalIdVerified { get; init; }
        public DateTime EventAtUtc { get; init; }
    }

    private sealed class RelationStatusRow
    {
        public Guid RequesterId { get; init; }
        public Guid ReceiverId { get; init; }
        public int Status { get; init; }
    }

    private sealed class UserProfileRow
    {
        public Guid UserId { get; init; }
        public string Username { get; init; } = null!;
        public string FirstName { get; init; } = null!;
        public string LastName { get; init; } = null!;
        public int UserGender { get; init; }
        public object BirthDate { get; init; } = null!;
        public string? CityName { get; init; }
        public Guid? CityId { get; init; }
        public Guid? AvatarAssetId { get; init; }
        public Guid? BannerAssetId { get; init; }
        public string? Bio { get; init; }
        public string? JobTitle { get; init; }
        public int? MbtiTypes { get; init; }
        public string? MoodWidgetJson { get; init; }
        public string? SocialLinksJson { get; init; }
        public string[]? Interests { get; init; }
        public bool IsFaceVerified { get; init; }
        public bool IsNationalIdVerified { get; init; }
        public bool IsSearchable { get; init; }
        public bool ShowContacts { get; init; }
        public bool ShowLastSeen { get; init; }
        public DateTime? LastSeenAtUtc { get; init; }
        public int TotalXp { get; init; }
        public int CurrentLevel { get; init; }
        public int NextLevelXp { get; init; }
        public decimal PublicScore { get; init; }
        public int RatingsCount { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}
