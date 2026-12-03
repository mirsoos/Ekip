using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UpdateProfileMedia;

public sealed record UpdateProfileMediaCommand(
    Guid UserId,
    Guid? AvatarAssetId = null,
    Guid? BannerAssetId = null,
    bool ClearAvatar = false,
    bool ClearBanner = false) : ICommand;