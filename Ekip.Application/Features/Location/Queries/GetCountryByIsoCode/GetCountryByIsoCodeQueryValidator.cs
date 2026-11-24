using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Location.Queries.GetCountryByIsoCode;

public sealed class GetCountryByIsoCodeQueryValidator : AbstractValidator<GetCountryByIsoCodeQuery>
{
    public GetCountryByIsoCodeQueryValidator()
    {
        RuleFor(x => x.IsoCode)
            .Must(v => v.TryNormalizeIsoCountryCode(out _))
            .WithError(LocationErrors.InvalidIsoCode);
    }
}