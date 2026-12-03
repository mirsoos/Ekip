using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateProfileMedia;

public sealed class UpdateProfileMediaCommandValidator
    : AbstractValidator<UpdateProfileMediaCommand>
{
    public UpdateProfileMediaCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.AvatarAssetId)
            .Must(id => id != Guid.Empty)
            .When(x => x.AvatarAssetId.HasValue)
            .WithError(MediaErrors.InvalidMediaAssetId);

        RuleFor(x => x.BannerAssetId)
            .Must(id => id != Guid.Empty)
            .When(x => x.BannerAssetId.HasValue)
            .WithError(MediaErrors.InvalidMediaAssetId);

        RuleFor(x => x)
            .Must(x => !(x.ClearAvatar && x.AvatarAssetId.HasValue))
            .WithError(MediaErrors.InvalidMediaAssetId);

        RuleFor(x => x)
            .Must(x => !(x.ClearBanner && x.BannerAssetId.HasValue))
            .WithError(MediaErrors.InvalidMediaAssetId);

        RuleFor(x => x)
            .Must(x => x.AvatarAssetId.HasValue || x.BannerAssetId.HasValue || x.ClearAvatar || x.ClearBanner)
            .WithError(MediaErrors.InvalidMediaAssetId);
    }
}