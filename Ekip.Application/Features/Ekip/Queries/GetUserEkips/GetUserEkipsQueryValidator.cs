using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Queries.GetUserEkips;

public sealed class GetUserEkipsQueryValidator : AbstractValidator<GetUserEkipsQuery>
{
    public GetUserEkipsQueryValidator()
    {
        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.RoleFilter)
            .IsInEnum()
            .When(x => x.RoleFilter.HasValue)
            .WithError(EkipErrors.InvalidMemberRole);

        RuleFor(x => x.LifecycleStatusFilter)
            .IsInEnum()
            .When(x => x.LifecycleStatusFilter.HasValue)
            .WithError(EkipErrors.InvalidLifecycleStatus);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor))
            .WithError(EkipErrors.InvalidCursor);
    }
}