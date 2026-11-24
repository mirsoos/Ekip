using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Queries.SearchCities;

internal sealed class SearchCitiesQueryHandler(ILocationQueries locationQueries)
    : IQueryHandler<SearchCitiesQuery, CursorPagedResult<CitySearchItemDto>>
{
    public async Task<Result<CursorPagedResult<CitySearchItemDto>>> Handle(
        SearchCitiesQuery request,
        CancellationToken cancellationToken)
    {
        var result = await locationQueries.SearchActiveCitiesInCountryAsync(
            request.CountryId,
            request.SearchTerm,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return result;
    }
}