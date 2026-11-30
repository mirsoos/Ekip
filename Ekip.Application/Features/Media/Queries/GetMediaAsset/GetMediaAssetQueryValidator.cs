using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Media;
using FluentValidation;

namespace Ekip.Application.Features.Media.Queries.GetMediaAsset;

public sealed class GetMediaAssetQueryValidator : AbstractValidator<GetMediaAssetQuery>
{
    public GetMediaAssetQueryValidator()
    {
        RuleFor(x => x.MediaAssetId)
            .NotEmpty()
            .WithError(MediaErrors.InvalidMediaAssetId);
    }
}