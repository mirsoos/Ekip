using Dapper;
using Ekip.Application.DTOs.Trend;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Trend;
using Ekip.Domain.Enums.Trend;

namespace Ekip.Persistence.Queries.Trend;

internal sealed class TrendQueries(ISqlConnectionFactory connectionFactory) : ITrendQueries
{
    private const string LatestAllTypesSql = """
        WITH latest_snapshot AS (
            SELECT MAX(created_at_utc) AS snapshot_time
            FROM city_trend_snapshot
            WHERE city_id = @CityId
        )
        SELECT
            s.id AS Id,
            s.city_id AS CityId,
            s.type AS Type,
            s.keyword AS Keyword,
            s.trend_score AS TrendScore,
            s.active_ekips_count AS ActiveEkipsCount,
            s.rank AS Rank,
            s.created_at_utc AS CalculatedAtUtc
        FROM city_trend_snapshot s
        INNER JOIN latest_snapshot ls ON ls.snapshot_time = s.created_at_utc
        WHERE s.city_id = @CityId
        ORDER BY s.rank ASC
        LIMIT @Limit;
        """;

    private const string LatestByTypeSql = """
        WITH latest_snapshot AS (
            SELECT MAX(created_at_utc) AS snapshot_time
            FROM city_trend_snapshot
            WHERE city_id = @CityId
        )
        SELECT
            s.id AS Id,
            s.city_id AS CityId,
            s.type AS Type,
            s.keyword AS Keyword,
            s.trend_score AS TrendScore,
            s.active_ekips_count AS ActiveEkipsCount,
            s.rank AS Rank,
            s.created_at_utc AS CalculatedAtUtc
        FROM city_trend_snapshot s
        INNER JOIN latest_snapshot ls ON ls.snapshot_time = s.created_at_utc
        WHERE s.city_id = @CityId
          AND s.type = @TrendType
        ORDER BY s.rank ASC
        LIMIT @Limit;
        """;

    private const string PopularSearchesSql = """
        SELECT
            normalized_query AS Query,
            SUM(results_count)::bigint AS SearchCount
        FROM search_query_log
        WHERE city_id = @CityId
          AND created_at_utc >= @SinceUtc
          AND results_count > 0
        GROUP BY normalized_query
        ORDER BY SearchCount DESC, Query ASC
        LIMIT @Limit;
        """;

    public async Task<IReadOnlyList<CityTrendItemDto>> GetLatestCityTrendsAsync(
        Guid cityId,
        TrendType? type,
        int limit,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var sql = type.HasValue ? LatestByTypeSql : LatestAllTypesSql;
        var command = new CommandDefinition(
            sql,
            new
            {
                CityId = cityId,
                TrendType = type.HasValue ? (int)type.Value : 0,
                Limit = limit
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<CityTrendRow>(command);
        return rows.Select(r => new CityTrendItemDto(
            r.Id,
            r.CityId,
            (TrendType)r.Type,
            r.Keyword,
            r.TrendScore,
            r.ActiveEkipsCount,
            r.Rank,
            r.CalculatedAtUtc)).ToList();
    }

    public async Task<IReadOnlyList<PopularSearchQueryDto>> GetPopularSearchQueriesAsync(
        Guid cityId,
        DateTime sinceUtc,
        int limit,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            PopularSearchesSql,
            new { CityId = cityId, SinceUtc = sinceUtc, Limit = limit },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<PopularSearchQueryDto>(command);
        return rows.AsList();
    }

    private sealed class CityTrendRow
    {
        public Guid Id { get; init; }
        public Guid CityId { get; init; }
        public int Type { get; init; }
        public string Keyword { get; init; } = null!;
        public decimal TrendScore { get; init; }
        public int ActiveEkipsCount { get; init; }
        public int Rank { get; init; }
        public DateTime CalculatedAtUtc { get; init; }
    }
}   