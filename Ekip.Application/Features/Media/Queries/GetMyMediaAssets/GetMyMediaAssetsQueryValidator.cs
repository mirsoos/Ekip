using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Media.Queries.GetMyMediaAssets;

public sealed class GetMyMediaAssetsQueryValidator : AbstractValidator<GetMyMediaAssetsQuery>
{
    public GetMyMediaAssetsQueryValidator()
    {
        RuleFor(x => x.UploaderId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.UsageContext)
            .IsInEnum()
            .When(x => x.UsageContext.HasValue)
            .WithError(MediaErrors.InvalidUsageContext);

        RuleFor(x => x.ModerationStatus)
            .IsInEnum()
            .When(x => x.ModerationStatus.HasValue)
            .WithError(MediaErrors.InvalidModerationStatus);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(MediaErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor))
            .WithError(MediaErrors.InvalidCursor);
    }
}