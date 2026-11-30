using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Events.Media;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Consumers.Media;

public sealed class MediaUploadedNsfwScanConsumer(
    IMediaRepository mediaRepository,
    IObjectStorageService objectStorageService,
    IImageNsfwScanner imageNsfwScanner,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<MediaUploadedNsfwScanConsumer> logger) : IConsumer<MediaUploadedDomainEvent>
{
    private static readonly TimeSpan ScanUrlExpiry = TimeSpan.FromMinutes(2);

    public async Task Consume(ConsumeContext<MediaUploadedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var mediaAsset = await mediaRepository.GetByIdForUpdateAsync(msg.MediaAssetId, ct);
        if (mediaAsset is null)
            return;

        if (!MediaAsset.RequiresModeration(mediaAsset.UsageContext) ||
            mediaAsset.ModerationStatus != MediaModerationStatus.Pending)
        {
            return;
        }

        var presignedRead = await objectStorageService.CreatePresignedReadUrlAsync(
            StorageBucketKind.Private,
            mediaAsset.StorageKey,
            ScanUrlExpiry,
            ct);

        var scanResult = await imageNsfwScanner.ScanImageByUrlAsync(
            presignedRead.ReadUrl,
            mediaAsset.StorageKey,
            ct);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (scanResult.IsSuccess && scanResult.NsfwProbability.HasValue)
        {
            var applyResult = mediaAsset.ApplyAiScanResult(
                scanResult.NsfwProbability.Value,
                imageNsfwScanner.Thresholds.ApproveThreshold,
                imageNsfwScanner.Thresholds.RejectThreshold,
                utcNow);

            if (applyResult.IsFailure)
                throw new InvalidOperationException(applyResult.Error.Message);
        }
        else
        {
            var errorMessage = string.IsNullOrWhiteSpace(scanResult.ErrorMessage)
                ? "AI image moderation scan failed."
                : scanResult.ErrorMessage;

            logger.LogWarning(
                "AI NSFW scan failed for media asset '{MediaAssetId}': {ErrorMessage}",
                mediaAsset.Id,
                errorMessage);

            var failResult = mediaAsset.MarkAiScanFailed(errorMessage, utcNow);
            if (failResult.IsFailure)
                throw new InvalidOperationException(failResult.Error.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}