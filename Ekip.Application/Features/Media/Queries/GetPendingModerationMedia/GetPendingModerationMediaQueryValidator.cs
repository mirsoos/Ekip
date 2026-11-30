using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Media;
using FluentValidation;

namespace Ekip.Application.Features.Media.Queries.GetPendingModerationMedia;

public sealed class GetPendingModerationMediaQueryValidator : AbstractValidator<GetPendingModerationMediaQuery>
{
    public GetPendingModerationMediaQueryValidator()
    {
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