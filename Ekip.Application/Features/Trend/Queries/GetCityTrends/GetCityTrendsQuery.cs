using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Trend;
using Ekip.Domain.Enums.Trend;

namespace Ekip.Application.Features.Trend.Queries.GetCityTrends;

public sealed record GetCityTrendsQuery(
    Guid CityId,
    TrendType? Type = null,
    int Limit = 15) : IQuery<IReadOnlyList<CityTrendItemDto>>;