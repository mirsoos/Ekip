using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Features.Location.Queries.FindNearestCity;

public sealed record FindNearestCityQuery(
    double Latitude,
    double Longitude,
    double MaxDistanceKm = 100.0) : IQuery<ResolvedLocationDto>;