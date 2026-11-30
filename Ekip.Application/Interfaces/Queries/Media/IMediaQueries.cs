using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Domain.Enums.Media;

namespace Ekip.Application.Interfaces.Queries.Media;

public interface IMediaQueries
{
    Task<MediaAssetDto?> GetByIdAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<MediaAssetDto>> GetByUploaderAsync(
        Guid uploaderId,
        MediaUsageContext? usageContext,
        MediaModerationStatus? moderationStatus,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<MediaAssetDto>> GetModerationQueueAsync(
        MediaModerationStatus? moderationStatus,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
}