using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Features.Location.Queries.GetCountryByIsoCode;

public sealed record GetCountryByIsoCodeQuery(string IsoCode) : IQuery<CountryDto>;