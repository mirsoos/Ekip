using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Trend;

namespace Ekip.Application.Features.Trend.Queries.GetPopularSearchQueries;

public sealed record GetPopularSearchQueriesQuery(
    Guid CityId,
    int Limit = 10) : IQuery<IReadOnlyList<PopularSearchQueryDto>>;