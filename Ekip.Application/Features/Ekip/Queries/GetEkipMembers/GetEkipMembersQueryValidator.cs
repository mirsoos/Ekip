using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipMembers;

public sealed class GetEkipMembersQueryValidator : AbstractValidator<GetEkipMembersQuery>
{
    public GetEkipMembersQueryValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);
    }
}