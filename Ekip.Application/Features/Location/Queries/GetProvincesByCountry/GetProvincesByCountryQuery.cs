using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Features.Location.Queries.GetProvincesByCountry;

public sealed record GetProvincesByCountryQuery(Guid CountryId) : IQuery<IReadOnlyList<ProvinceDto>>;