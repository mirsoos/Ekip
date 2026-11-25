using Ekip.Application.Caching;
using Ekip.Application.DTOs.Trend;
using Ekip.Application.Interfaces;
using StackExchange.Redis;

namespace Ekip.Infrastructure.Caching.Redis;

internal sealed class RedisSearchQueryAggregator(IConnectionMultiplexer connectionMultiplexer)
    : ISearchQueryAggregator
{
    private static readonly TimeSpan BufferTtl = TimeSpan.FromHours(48);

    public async Task RecordSearchAsync(
        Guid cityId,
        string normalizedQuery,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var db = connectionMultiplexer.GetDatabase();
        var date = DateOnly.FromDateTime(utcNow);
        var bufferKey = RedisSchemaKey.SearchQueryBuffer(cityId, date);
        var citiesKey = RedisSchemaKey.SearchQueryActiveCities(date);

        var batch = db.CreateBatch();
        var t1 = batch.SortedSetIncrementAsync(bufferKey, normalizedQuery, 1.0);
        var t2 = batch.KeyExpireAsync(bufferKey, BufferTtl);
        var t3 = batch.SetAddAsync(citiesKey, cityId.ToString("D"));
        var t4 = batch.KeyExpireAsync(citiesKey, BufferTtl);
        batch.Execute();

        await Task.WhenAll(t1, t2, t3, t4);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveCityIdsAsync(
        DateOnly utcDate,
        CancellationToken cancellationToken = default)
    {
        var db = connectionMultiplexer.GetDatabase();
        var members = await db.SetMembersAsync(RedisSchemaKey.SearchQueryActiveCities(utcDate));

        var result = new List<Guid>(members.Length);
        foreach (var member in members)
        {
            if (Guid.TryParseExact(member.ToString(), "D", out var cityId) && cityId != Guid.Empty)
                result.Add(cityId);
        }

        return result;
    }

    public async Task<IReadOnlyList<PopularSearchQueryDto>> GetTopQueriesAsync(
        Guid cityId,
        DateOnly utcDate,
        int topCount,
        CancellationToken cancellationToken = default)
    {
        var db = connectionMultiplexer.GetDatabase();
        var entries = await db.SortedSetRangeByRankWithScoresAsync(
            RedisSchemaKey.SearchQueryBuffer(cityId, utcDate),
            start: 0,
            stop: topCount - 1,
            order: Order.Descending);

        return entries
            .Select(e => new PopularSearchQueryDto(e.Element.ToString(), (long)e.Score))
            .ToList();
    }

    public async Task ClearCityBufferAsync(
        Guid cityId,
        DateOnly utcDate,
        CancellationToken cancellationToken = default)
    {
        var db = connectionMultiplexer.GetDatabase();
        var bufferKey = RedisSchemaKey.SearchQueryBuffer(cityId, utcDate);
        var citiesKey = RedisSchemaKey.SearchQueryActiveCities(utcDate);

        var batch = db.CreateBatch();
        var t1 = batch.KeyDeleteAsync(bufferKey);
        var t2 = batch.SetRemoveAsync(citiesKey, cityId.ToString("D"));
        batch.Execute();

        await Task.WhenAll(t1, t2);
    }
}