using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Queries.FindNearestCity;

internal sealed class FindNearestCityQueryHandler(ILocationQueries locationQueries)
    : IQueryHandler<FindNearestCityQuery, ResolvedLocationDto>
{
    public async Task<Result<ResolvedLocationDto>> Handle(
        FindNearestCityQuery request,
        CancellationToken cancellationToken)
    {
        var resolved = await locationQueries.FindNearestActiveCityAsync(
            request.Latitude,
            request.Longitude,
            request.MaxDistanceKm,
            cancellationToken);

        return resolved is not null
            ? resolved
            : LocationErrors.NoNearbyActiveCity;
    }
}