using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Features.Location.Queries.GetCitiesByProvince;

public sealed record GetCitiesByProvinceQuery(Guid ProvinceId) : IQuery<IReadOnlyList<CityDto>>;