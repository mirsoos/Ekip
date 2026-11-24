using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Features.Location.Queries.SearchCities;

public sealed record SearchCitiesQuery(
    Guid CountryId,
    string? SearchTerm = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<CitySearchItemDto>>;