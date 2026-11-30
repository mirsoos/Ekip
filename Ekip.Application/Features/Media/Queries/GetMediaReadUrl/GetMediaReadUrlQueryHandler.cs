using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Media;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Media.Queries.GetMediaReadUrl;

internal sealed class GetMediaReadUrlQueryHandler(
    IMediaQueries mediaQueries,
    IObjectStorageService objectStorageService) : IQueryHandler<GetMediaReadUrlQuery, MediaReadUrlDto>
{
    public async Task<Result<MediaReadUrlDto>> Handle(
        GetMediaReadUrlQuery request,
        CancellationToken cancellationToken)
    {
        var asset = await mediaQueries.GetByIdAsync(request.MediaAssetId, cancellationToken);
        if (asset is null)
            return MediaErrors.NotFound;

        var isOwner = request.RequesterId.HasValue && asset.UploaderId == request.RequesterId.Value;

        if (asset.UsageContext is MediaUsageContext.UserAvatar or MediaUsageContext.UserBanner)
        {
            return new MediaReadUrlDto(
                asset.Id,
                objectStorageService.BuildPublicUrl(asset.StorageKey),
                IsPublicUrl: true,
                ExpiresAtUtc: null);
        }

        if (asset.UsageContext == MediaUsageContext.EkipCover)
        {
            if (asset.ModerationStatus == MediaModerationStatus.Approved)
            {
                return new MediaReadUrlDto(
                    asset.Id,
                    objectStorageService.BuildPublicUrl(asset.StorageKey),
                    IsPublicUrl: true,
                    ExpiresAtUtc: null);
            }

            if (!request.IsAdmin && !isOwner)
                return MediaErrors.NotReadyForRead;

            var presigned = await objectStorageService.CreatePresignedReadUrlAsync(
                StorageBucketKind.Private,
                asset.StorageKey,
                expiryOverride: null,
                cancellationToken);

            return new MediaReadUrlDto(
                asset.Id,
                presigned.ReadUrl,
                IsPublicUrl: false,
                ExpiresAtUtc: presigned.ExpiresAtUtc);
        }

        if (asset.UsageContext == MediaUsageContext.AbuseReportEvidence)
        {
            if (!request.IsAdmin && !isOwner)
                return MediaErrors.AccessDenied;

            var presigned = await objectStorageService.CreatePresignedReadUrlAsync(
                StorageBucketKind.Private,
                asset.StorageKey,
                expiryOverride: null,
                cancellationToken);

            return new MediaReadUrlDto(
                asset.Id,
                presigned.ReadUrl,
                IsPublicUrl: false,
                ExpiresAtUtc: presigned.ExpiresAtUtc);
        }

        if (!isOwner)
            return MediaErrors.AccessDenied;

        var privatePresigned = await objectStorageService.CreatePresignedReadUrlAsync(
            StorageBucketKind.Private,
            asset.StorageKey,
            expiryOverride: null,
            cancellationToken);

        return new MediaReadUrlDto(
            asset.Id,
            privatePresigned.ReadUrl,
            IsPublicUrl: false,
            ExpiresAtUtc: privatePresigned.ExpiresAtUtc);
    }
}