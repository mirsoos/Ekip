namespace Ekip.Application.DTOs.Trend;
public sealed record PopularSearchQueryDto(
    string Query,
    long SearchCount);