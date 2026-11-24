using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Features.Location.Queries.GetActiveCountries;

public sealed record GetActiveCountriesQuery : IQuery<IReadOnlyList<CountryDto>>;