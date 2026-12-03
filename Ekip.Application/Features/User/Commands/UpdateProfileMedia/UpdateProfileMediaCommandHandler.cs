using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UpdateProfileMedia;

internal sealed class UpdateProfileMediaCommandHandler(
    IUserRepository userRepository,
    IMediaRepository mediaRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProfileMediaCommand>
{
    public async Task<Result> Handle(
        UpdateProfileMediaCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, cancellationToken);
        if (profile is null)
            return UserErrors.ProfileNotFound;

        var (avatarId, avatarError) = await ResolveAssetIdAsync(
            request.AvatarAssetId,
            request.ClearAvatar,
            profile.AvatarAssetId,
            request.UserId,
            MediaUsageContext.UserAvatar,
            cancellationToken);

        if (avatarError is not null)
            return avatarError;

        var (bannerId, bannerError) = await ResolveAssetIdAsync(
            request.BannerAssetId,
            request.ClearBanner,
            profile.BannerAssetId,
            request.UserId,
            MediaUsageContext.UserBanner,
            cancellationToken);

        if (bannerError is not null)
            return bannerError;

        profile.UpdateMedia(avatarId, bannerId);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), cancellationToken);

        return Result.Success();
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