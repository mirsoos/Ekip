using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Media;
using Ekip.Application.Mappings;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Media.Queries.GetMediaAsset;

internal sealed class GetMediaAssetQueryHandler(
    IMediaQueries mediaQueries,
    IObjectStorageService objectStorageService) : IQueryHandler<GetMediaAssetQuery, MediaAssetDto>
{
    public async Task<Result<MediaAssetDto>> Handle(
        GetMediaAssetQuery request,
        CancellationToken cancellationToken)
    {
        var asset = await mediaQueries.GetByIdAsync(request.MediaAssetId, cancellationToken);
        if (asset is null)
            return MediaErrors.NotFound;

        var isPubliclyVisible = MediaAsset.IsPublicContext(asset.UsageContext) &&
                                asset.ModerationStatus == MediaModerationStatus.Approved;

        var isOwner = request.RequesterId.HasValue && asset.UploaderId == request.RequesterId.Value;

        var isAdminAllowed = request.IsAdmin &&
                             asset.UsageContext is MediaUsageContext.EkipCover or MediaUsageContext.AbuseReportEvidence;

        if (!isPubliclyVisible && !isOwner && !isAdminAllowed)
            return MediaErrors.AccessDenied;

        return MediaDtoMapper.WithPublicUrl(asset, objectStorageService);
    }
}