using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Queries.GetMySavedEkips;

public sealed class GetMySavedEkipsQueryValidator : AbstractValidator<GetMySavedEkipsQuery>
{
    public GetMySavedEkipsQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .WithError(EkipErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}