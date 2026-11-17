using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipDetails;

public sealed class GetEkipDetailsQueryValidator : AbstractValidator<GetEkipDetailsQuery>
{
    public GetEkipDetailsQueryValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.ViewerUserId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(EkipErrors.InvalidUserId);
    }
}