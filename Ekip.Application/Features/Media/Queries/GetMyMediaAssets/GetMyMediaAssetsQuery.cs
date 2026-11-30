using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Domain.Enums.Media;

namespace Ekip.Application.Features.Media.Queries.GetMyMediaAssets;

public sealed record GetMyMediaAssetsQuery(
    Guid UploaderId,
    MediaUsageContext? UsageContext = null,
    MediaModerationStatus? ModerationStatus = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<MediaAssetDto>>;