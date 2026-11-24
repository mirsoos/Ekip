using Ekip.Application.DTOs.Location;
using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Queries.SearchCities;

public sealed class SearchCitiesQueryValidator : AbstractValidator<SearchCitiesQuery>
{
    public SearchCitiesQueryValidator()
    {
        RuleFor(x => x.CountryId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidCountryId);

        RuleFor(x => x.SearchTerm)
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidSearchQuery)
            .When(x => !string.IsNullOrWhiteSpace(x.SearchTerm));

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(LocationErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeComposite<CitySearchCursor>(c, out _))
            .WithError(LocationErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}