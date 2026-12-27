using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Application.Interfaces.Repositories.User;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UpdateProfileMedia;

internal sealed class UpdateProfileMediaCommandHandler(
    IUserRepository userRepository,
    IMediaRepository mediaRepository,
    IFaceVerificationRepository faceVerificationRepository,
    INotificationRepository notificationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateProfileMediaCommand>
{
    public async Task<Result> Handle(
        UpdateProfileMediaCommand request,
        CancellationToken cancellationToken)
    {
        var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
            if (account is null)
                return UserErrors.UserNotFound;

            var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, ct);
            if (profile is null)
                return UserErrors.ProfileNotFound;

            var previousAvatarId = profile.AvatarAssetId;

            var (avatarId, avatarError) = await ResolveAssetIdAsync(
                request.AvatarAssetId,
                request.ClearAvatar,
                profile.AvatarAssetId,
                request.UserId,
                MediaUsageContext.UserAvatar,
                ct);

            if (avatarError is not null)
                return avatarError;

            var (bannerId, bannerError) = await ResolveAssetIdAsync(
                request.BannerAssetId,
                request.ClearBanner,
                profile.BannerAssetId,
                request.UserId,
                MediaUsageContext.UserBanner,
                ct);

            if (bannerError is not null)
                return bannerError;

            profile.UpdateMedia(avatarId, bannerId);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (request.ClearAvatar && account.IsFaceVerified)
            {
                var revokeResult = account.RevokeFaceVerification(utcNow);
                if (revokeResult.IsFailure)
                    return revokeResult.Error;

                var notifResult = NotificationEntity.Create(
                    recipientId: request.UserId,
                    type: NotificationType.FaceVerificationRevoked,
                    title: "Face verification removed",
                    body: "Your face verification badge was removed because you cleared your profile avatar.",
                    utcNow: utcNow);

                if (notifResult.IsSuccess)
                    notificationRepository.Add(notifResult.Value);
            }
            else if (avatarId.HasValue &&
                     avatarId != previousAvatarId &&
                     account.IsFaceVerified &&
                     account.VerifiedFaceAssetId.HasValue &&
                     !await faceVerificationRepository.HasPendingAttemptAsync(request.UserId, ct))
            {
                var reVerifyAttempt = FaceVerificationAttempt.Create(
                    userId: request.UserId,
                    avatarAssetId: avatarId.Value,
                    selfieAssetId: account.VerifiedFaceAssetId.Value,
                    isAvatarReVerification: true,
                    utcNow: utcNow);

                faceVerificationRepository.Add(reVerifyAttempt);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        if (result.IsSuccess)
            await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), CancellationToken.None);

        return result;
    }

    private async Task<(Guid? AssetId, Error? Error)> ResolveAssetIdAsync(
        Guid? requestedId,
        bool clear,
        Guid? currentId,
        Guid userId,
        MediaUsageContext expectedContext,
        CancellationToken cancellationToken)
    {
        if (clear)
            return (null, null);

        if (!requestedId.HasValue)
            return (currentId, null);

        var asset = await mediaRepository.GetByIdAsync(requestedId.Value, cancellationToken);
        if (asset is null)
            return (null, MediaErrors.NotFound);

        if (asset.UploaderId != userId)
            return (null, MediaErrors.AccessDenied);

        if (asset.UsageContext != expectedContext)
            return (null, MediaErrors.InvalidUsageContext);

        if (asset.ModerationStatus != MediaModerationStatus.Approved)
            return (null, MediaErrors.NotReadyForRead);

        return (asset.Id, null);
    }
}