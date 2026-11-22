using System.Text.Json;
using Ekip.Application.Interfaces;
using StackExchange.Redis;

namespace Ekip.Infrastructure.Caching.Redis;

internal sealed class RedisCacheService(IConnectionMultiplexer connectionMultiplexer) : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private IDatabase Database => connectionMultiplexer.GetDatabase();

    private static readonly LuaScript IncrementWithExpiryScript = LuaScript.Prepare(
        """
        local current = redis.call('INCR', @key)
        if current == 1 or redis.call('TTL', @key) == -1 then
            redis.call('PEXPIRE', @key, @ttlMs)
        end
        return current
        """);

    public async Task<long> IncrementAsync(
        string key,
        TimeSpan? expirationIfNew = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        if (!expirationIfNew.HasValue)
            return await Database.StringIncrementAsync(key);

        var ttlMs = Math.Max(1L, (long)expirationIfNew.Value.TotalMilliseconds);
        var result = await Database.ScriptEvaluateAsync(
            IncrementWithExpiryScript,
            new { key = (RedisKey)key, ttlMs });

        return (long)result;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var value = await Database.StringGetAsync(key);
        if (value.IsNullOrEmpty)
            return default;

        return JsonSerializer.Deserialize<T>(((ReadOnlyMemory<byte>)value!).Span, JsonOptions);
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var payload = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
        await Database.StringSetAsync(key, payload, expiration);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        await Database.KeyDeleteAsync(key);
    }

    private static readonly LuaScript TryIncrementWithLimitScript = LuaScript.Prepare(
        """
        if redis.call('EXISTS', @key) == 0 then
            local seed = tonumber(@seedIfMissing)
            if seed > 0 then
                redis.call('SET', @key, seed, 'PX', @ttlMs)
            end
        end
        local current = tonumber(redis.call('GET', @key) or '0')
        local limit = tonumber(@limit)
        if current >= limit then
            return {0, current}
        end
        local updated = redis.call('INCR', @key)
        if updated == 1 or redis.call('PTTL', @key) < 0 then
            redis.call('PEXPIRE', @key, @ttlMs)
        end
        return {1, updated}
        """);

    private static readonly LuaScript DecrementFloorZeroScript = LuaScript.Prepare(
        """
        local current = tonumber(redis.call('GET', @key) or '0')
        if current > 0 then
            return redis.call('DECR', @key)
        end
        return 0
        """);

    public async Task<long?> GetCounterAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var value = await Database.StringGetAsync(key);
        if (value.IsNullOrEmpty || !long.TryParse(value.ToString(), out var parsed))
            return null;

        return parsed;
    }

    public async Task<(bool Allowed, long CurrentCount)> TryIncrementWithLimitAsync(
        string key,
        long limit,
        long seedIfMissing,
        TimeSpan expirationIfNew,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var ttlMs = Math.Max(1L, (long)expirationIfNew.TotalMilliseconds);
        var rawResult = (RedisResult[]?)await Database.ScriptEvaluateAsync(
            TryIncrementWithLimitScript,
            new
            {
                key = (RedisKey)key,
                limit = Math.Max(0L, limit),
                seedIfMissing = Math.Max(0L, seedIfMissing),
                ttlMs
            });

        var allowed = rawResult is { Length: >= 2 } && (long)rawResult[0] == 1;
        var currentCount = rawResult is { Length: >= 2 } ? (long)rawResult[1] : Math.Max(0L, limit);
        return (allowed, currentCount);
    }

    public async Task<long> DecrementFloorZeroAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var result = await Database.ScriptEvaluateAsync(
            DecrementFloorZeroScript,
            new { key = (RedisKey)key });

        return (long)result;
    }
}