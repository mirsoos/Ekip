using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Queries.GetCitiesByProvince;

public sealed class GetCitiesByProvinceQueryValidator : AbstractValidator<GetCitiesByProvinceQuery>
{
    public GetCitiesByProvinceQueryValidator()
    {
        RuleFor(x => x.ProvinceId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidProvinceId);
    }
}