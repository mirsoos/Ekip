using Ekip.Domain.Enums.Trend;

namespace Ekip.Application.DTOs.Trend;
public sealed record CityTrendItemDto(
    Guid Id,
    Guid CityId,
    TrendType Type,
    string Keyword,
    decimal TrendScore,
    int ActiveEkipsCount,
    int Rank,
    DateTime CalculatedAtUtc);