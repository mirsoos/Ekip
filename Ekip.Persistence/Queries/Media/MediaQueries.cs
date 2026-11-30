using System.Text;
using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Media;
using Ekip.Domain.Enums.Media;

namespace Ekip.Persistence.Queries.Media;

internal sealed class MediaQueries(ISqlConnectionFactory connectionFactory) : IMediaQueries
{
    private const string SelectColumns = """
        SELECT
            id AS Id,
            uploader_id AS UploaderId,
            usage_context AS UsageContext,
            storage_key AS StorageKey,
            moderation_status AS ModerationStatus,
            nsfw_probability AS NsfwProbability,
            error AS Error,
            scanned_at_utc AS ScannedAtUtc,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM media_asset
        """;

    private const string GetByIdSql = SelectColumns + """

        WHERE id = @MediaAssetId
          AND is_deleted = FALSE
        LIMIT 1;
        """;

    public async Task<MediaAssetDto?> GetByIdAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetByIdSql,
            new { MediaAssetId = mediaAssetId },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<MediaAssetRow>(command);
        return row is null ? null : MapToDto(row);
    }

    public async Task<CursorPagedResult<MediaAssetDto>> GetByUploaderAsync(
        Guid uploaderId,
        MediaUsageContext? usageContext,
        MediaModerationStatus? moderationStatus,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<MediaAssetDto>.Empty;

        var conditions = new List<string>(5)
        {
            "is_deleted = FALSE",
            "uploader_id = @UploaderId"
        };

        var parameters = new DynamicParameters();
        parameters.Add("UploaderId", uploaderId);
        parameters.Add("FetchLimit", pageSize + 1);

        if (usageContext.HasValue)
        {
            conditions.Add("usage_context = @UsageContext");
            parameters.Add("UsageContext", (int)usageContext.Value);
        }

        if (moderationStatus.HasValue)
        {
            conditions.Add("moderation_status = @ModerationStatus");
            parameters.Add("ModerationStatus", (int)moderationStatus.Value);
        }

        if (cursorId.HasValue)
        {
            conditions.Add("id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        return await ExecutePagedQueryAsync(conditions, parameters, pageSize, cancellationToken);
    }

    public async Task<CursorPagedResult<MediaAssetDto>> GetModerationQueueAsync(
        MediaModerationStatus? moderationStatus,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<MediaAssetDto>.Empty;

        var conditions = new List<string>(4)
        {
            "is_deleted = FALSE",
            "usage_context = @ModeratedUsageContext"
        };

        var parameters = new DynamicParameters();
        parameters.Add("ModeratedUsageContext", (int)MediaUsageContext.EkipCover);
        parameters.Add("FetchLimit", pageSize + 1);

        if (moderationStatus.HasValue)
        {
            conditions.Add("moderation_status = @ModerationStatus");
            parameters.Add("ModerationStatus", (int)moderationStatus.Value);
        }

        if (cursorId.HasValue)
        {
            conditions.Add("id < @CursorId");
            parameters.Add("CursorId", cursorId.Value);
        }

        return await ExecutePagedQueryAsync(conditions, parameters, pageSize, cancellationToken);
    }

    private async Task<CursorPagedResult<MediaAssetDto>> ExecutePagedQueryAsync(
        List<string> conditions,
        DynamicParameters parameters,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var sqlBuilder = new StringBuilder(SelectColumns);
        sqlBuilder.Append("\nWHERE ");
        sqlBuilder.Append(string.Join("\n  AND ", conditions));
        sqlBuilder.Append("\nORDER BY id DESC\nLIMIT @FetchLimit;");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sqlBuilder.ToString(),
            parameters,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<MediaAssetRow>(command);
        var items = rows.Select(MapToDto).ToList();

        return CursorPagedResult<MediaAssetDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    private static MediaAssetDto MapToDto(MediaAssetRow row) => new(
        row.Id,
        row.UploaderId,
        (MediaUsageContext)row.UsageContext,
        row.StorageKey,
        (MediaModerationStatus)row.ModerationStatus,
        row.NsfwProbability,
        row.Error,
        row.ScannedAtUtc,
        row.CreatedAtUtc,
        row.UpdatedAtUtc);

    private sealed class MediaAssetRow
    {
        public Guid Id { get; init; }
        public Guid UploaderId { get; init; }
        public int UsageContext { get; init; }
        public string StorageKey { get; init; } = null!;
        public int ModerationStatus { get; init; }
        public decimal? NsfwProbability { get; init; }
        public string? Error { get; init; }
        public DateTime? ScannedAtUtc { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime? UpdatedAtUtc { get; init; }
    }
}