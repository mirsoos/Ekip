using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Media;

namespace Ekip.Application.Mappings;

internal static class MediaDtoMapper
{
    public static MediaAssetDto ToDto(
        MediaAsset asset,
        IObjectStorageService objectStorageService)
    {
        var publicUrl = ResolvePublicUrl(
            asset.UsageContext,
            asset.ModerationStatus,
            asset.StorageKey,
            objectStorageService);

        return new MediaAssetDto(
            asset.Id,
            asset.UploaderId,
            asset.UsageContext,
            asset.StorageKey,
            asset.ModerationStatus,
            asset.NsfwProbability,
            asset.Error,
            asset.ScannedAtUtc,
            asset.CreatedAtUtc,
            asset.UpdatedAtUtc,
            publicUrl);
    }

    public static MediaAssetDto WithPublicUrl(
        MediaAssetDto dto,
        IObjectStorageService objectStorageService)
    {
        var publicUrl = ResolvePublicUrl(
            dto.UsageContext,
            dto.ModerationStatus,
            dto.StorageKey,
            objectStorageService);

        return publicUrl is null ? dto : dto with { PublicUrl = publicUrl };
    }

    private static string? ResolvePublicUrl(
        MediaUsageContext usageContext,
        MediaModerationStatus moderationStatus,
        string storageKey,
        IObjectStorageService objectStorageService)
    {
        if (!MediaAsset.IsPublicContext(usageContext) ||
            moderationStatus != MediaModerationStatus.Approved)
        {
            return null;
        }

        return objectStorageService.BuildPublicUrl(storageKey);
    }
}