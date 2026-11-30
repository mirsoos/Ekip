using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Media;
using FluentValidation;

namespace Ekip.Application.Features.Media.Queries.GetMediaReadUrl;

public sealed class GetMediaReadUrlQueryValidator : AbstractValidator<GetMediaReadUrlQuery>
{
    public GetMediaReadUrlQueryValidator()
    {
        RuleFor(x => x.MediaAssetId)
            .NotEmpty()
            .WithError(MediaErrors.InvalidMediaAssetId);
    }
}