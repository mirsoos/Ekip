using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.Media;
using Ekip.Domain.Policies;
using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Media;

public sealed class MediaModerationCompletedConsumer(
    IMediaRepository mediaRepository,
    IObjectStorageService objectStorageService,
    IGamificationRepository gamificationRepository,
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<MediaModerationCompletedConsumer> logger) : IConsumer<MediaModerationCompletedDomainEvent>
{
    public async Task Consume(ConsumeContext<MediaModerationCompletedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var mediaAsset = await mediaRepository.GetByIdAsync(msg.MediaAssetId, ct);
        if (mediaAsset is null)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (msg.Status == MediaModerationStatus.Approved)
        {
            if (MediaAsset.IsPublicContext(mediaAsset.UsageContext))
            {
                await objectStorageService.CopyObjectAsync(
                    StorageBucketKind.Private,
                    mediaAsset.StorageKey,
                    StorageBucketKind.Public,
                    mediaAsset.StorageKey,
                    ct);
            }

            if (!await notificationRepository.ExistsForEventAsync(
                    msg.UploaderId,
                    NotificationType.MediaModerationApproved,
                    msg.MediaAssetId,
                    ct))
            {
                var notificationResult = NotificationEntity.Create(
                    recipientId: msg.UploaderId,
                    type: NotificationType.MediaModerationApproved,
                    title: "Cover Image Approved",
                    body: "Your ekip cover image has been approved and is now live.",
                    utcNow: utcNow,
                    referenceEntityId: msg.MediaAssetId,
                    deepLink: $"/media/{msg.MediaAssetId:D}");

                if (notificationResult.IsFailure)
                    throw new InvalidOperationException(notificationResult.Error.Message);

                notificationRepository.Add(notificationResult.Value);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        if (msg.Status == MediaModerationStatus.Rejected)
        {
            var idempotencyKey = context.MessageId ?? msg.MediaAssetId;

            if (!await gamificationRepository.LedgerEntryExistsAsync(idempotencyKey, ct))
            {
                var summary = await gamificationRepository.GetSummaryForUpdateAsync(msg.UploaderId, ct);
                if (summary is null)
                {
                    logger.LogWarning(
                        "Gamification summary was not found for user '{UserId}' while applying NSFW violation penalty for media '{MediaAssetId}'.",
                        msg.UploaderId,
                        msg.MediaAssetId);
                }
                else
                {
                    var penaltyResult = ReputationPolicy.GetReward(ReputationEventType.NsfwViolation);
                    if (penaltyResult.IsFailure)
                        throw new InvalidOperationException(penaltyResult.Error.Message);

                    var delta = penaltyResult.Value;
                    var applyResult = summary.ApplyReputationEvent(
                        ReputationEventType.NsfwViolation,
                        delta.XpDelta,
                        delta.HonorDelta,
                        utcNow);

                    if (applyResult.IsFailure)
                        throw new InvalidOperationException(applyResult.Error.Message);

                    var ledgerResult = ReputationLedger.Create(
                        userId: msg.UploaderId,
                        eventType: ReputationEventType.NsfwViolation,
                        xpDelta: delta.XpDelta,
                        xpBalanceAfter: summary.TotalXp,
                        honorDelta: delta.HonorDelta,
                        honorBalanceAfter: summary.TotalHonor,
                        idempotencyKey: idempotencyKey,
                        actorId: null,
                        description: "Uploaded ekip cover image violated NSFW moderation policy.",
                        referenceEntityType: nameof(MediaAsset),
                        referenceEntityId: msg.MediaAssetId);

                    if (ledgerResult.IsFailure)
                        throw new InvalidOperationException(ledgerResult.Error.Message);

                    gamificationRepository.AddLedgerEntry(ledgerResult.Value);
                }
            }

            if (!await notificationRepository.ExistsForEventAsync(
                    msg.UploaderId,
                    NotificationType.MediaModerationRejected,
                    msg.MediaAssetId,
                    ct))
            {
                var notificationResult = NotificationEntity.Create(
                    recipientId: msg.UploaderId,
                    type: NotificationType.MediaModerationRejected,
                    title: "Cover Image Rejected",
                    body: "Your ekip cover image was rejected because it violated our community guidelines.",
                    utcNow: utcNow,
                    referenceEntityId: msg.MediaAssetId,
                    deepLink: $"/media/{msg.MediaAssetId:D}");

                if (notificationResult.IsFailure)
                    throw new InvalidOperationException(notificationResult.Error.Message);

                notificationRepository.Add(notificationResult.Value);
            }

            await unitOfWork.SaveChangesAsync(ct);
        }
    }
}