using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Events.User;
using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.User;

public sealed class FaceVerificationRequestedConsumer(
    IFaceVerificationRepository faceVerificationRepository,
    IUserRepository userRepository,
    IMediaRepository mediaRepository,
    INotificationRepository notificationRepository,
    IFaceVerificationService faceVerificationService,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<FaceVerificationRequestedConsumer> logger) : IConsumer<FaceVerificationRequestedDomainEvent>
{
    public async Task Consume(ConsumeContext<FaceVerificationRequestedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var attempt = await faceVerificationRepository.GetForUpdateAsync(msg.AttemptId, ct);
        if (attempt is null || attempt.Status != FaceVerificationStatus.Pending)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var avatarMedia = await mediaRepository.GetByIdAsync(msg.AvatarAssetId, ct);
        var selfieMedia = await mediaRepository.GetByIdAsync(msg.SelfieAssetId, ct);

        if (avatarMedia is null || selfieMedia is null)
        {
            attempt.MarkFailed("Referenced media asset was not found.", utcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var referenceBucket = MediaAsset.IsPublicContext(avatarMedia.UsageContext)
            ? StorageBucketKind.Public
            : StorageBucketKind.Private;

        var selfieBucket = MediaAsset.IsPublicContext(selfieMedia.UsageContext)
            ? StorageBucketKind.Public
            : StorageBucketKind.Private;

        var comparison = await faceVerificationService.VerifyFacesAsync(
            referenceBucket,
            avatarMedia.StorageKey,
            selfieBucket,
            selfieMedia.StorageKey,
            checkLiveness: !msg.IsAvatarReVerification,
            ct);

        if (!comparison.IsSuccess)
        {
            logger.LogWarning(
                "Face verification failed due to engine/storage error for user '{UserId}', attempt '{AttemptId}': {Error}",
                msg.UserId,
                msg.AttemptId,
                comparison.ErrorMessage);

            attempt.MarkFailed(comparison.ErrorMessage ?? "Face verification engine failure.", utcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var account = await userRepository.GetAccountByIdForUpdateAsync(msg.UserId, ct);
        if (account is null)
        {
            attempt.MarkFailed("User account was not found.", utcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        if (comparison.IsMatch)
        {
            attempt.Approve(comparison.SimilarityScore, comparison.LivenessScore, utcNow);

            if (!msg.IsAvatarReVerification)
            {
                account.MarkFaceVerified(utcNow, msg.SelfieAssetId);

                var notif = NotificationEntity.Create(
                    recipientId: msg.UserId,
                    type: NotificationType.FaceVerificationApproved,
                    title: "Face verification approved",
                    body: "Your profile face verification is complete and your trusted badge is now active.",
                    utcNow: utcNow,
                    referenceEntityId: attempt.Id);

                if (notif.IsSuccess)
                    notificationRepository.Add(notif.Value);
            }
        }
        else
        {
            attempt.Reject(
                comparison.SimilarityScore,
                comparison.LivenessScore,
                comparison.FailureReason ?? "Faces did not match.",
                utcNow);

            if (msg.IsAvatarReVerification)
            {
                account.RevokeFaceVerification(utcNow);

                var notif = NotificationEntity.Create(
                    recipientId: msg.UserId,
                    type: NotificationType.FaceVerificationRevoked,
                    title: "Face verification badge removed",
                    body: "Your new profile avatar did not match your verified face. You can submit a new face verification anytime.",
                    utcNow: utcNow,
                    referenceEntityId: attempt.Id);

                if (notif.IsSuccess)
                    notificationRepository.Add(notif.Value);
            }
            else
            {
                var notif = NotificationEntity.Create(
                    recipientId: msg.UserId,
                    type: NotificationType.FaceVerificationRejected,
                    title: "Face verification not approved",
                    body: comparison.FailureReason ?? "Your selfie did not match your profile avatar. Please try again with clearer lighting.",
                    utcNow: utcNow,
                    referenceEntityId: attempt.Id);

                if (notif.IsSuccess)
                    notificationRepository.Add(notif.Value);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(msg.UserId), CancellationToken.None);
    }
}