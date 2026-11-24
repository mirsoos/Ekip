using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Queries.GetProvincesByCountry;

public sealed class GetProvincesByCountryQueryValidator : AbstractValidator<GetProvincesByCountryQuery>
{
    public GetProvincesByCountryQueryValidator()
    {
        RuleFor(x => x.CountryId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidCountryId);
    }
}