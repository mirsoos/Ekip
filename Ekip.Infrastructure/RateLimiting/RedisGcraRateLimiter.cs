using Ekip.Application.Caching;
using Ekip.Application.DTOs.RateLimiting;
using Ekip.Application.Interfaces;
using StackExchange.Redis;

namespace Ekip.Infrastructure.RateLimiting;

internal sealed class RedisGcraRateLimiter(IConnectionMultiplexer connectionMultiplexer) : IRateLimiterService
{
    private static readonly LuaScript GcraScript = LuaScript.Prepare(
        """
        local time = redis.call('TIME')
        local nowMs = (tonumber(time[1]) * 1000) + math.floor(tonumber(time[2]) / 1000)

        local emissionIntervalMs = tonumber(@emissionIntervalMs)
        local burstOffsetMs = tonumber(@burstOffsetMs)

        local tat = tonumber(redis.call('GET', @key))
        if not tat or tat < nowMs then
            tat = nowMs
        end

        local newTat = tat + emissionIntervalMs
        local allowAt = newTat - burstOffsetMs

        if nowMs < allowAt then
            local retryAfterMs = math.max(1, math.ceil(allowAt - nowMs))
            local resetAfterMs = math.max(0, math.ceil(tat - nowMs))
            return { 0, 0, retryAfterMs, resetAfterMs }
        end

        local ttlMs = math.max(1, math.ceil(newTat - nowMs))
        redis.call('PSETEX', @key, ttlMs, tostring(newTat))

        local remaining = math.max(0, math.floor((burstOffsetMs - (newTat - nowMs)) / emissionIntervalMs))
        local resetAfterMs = math.max(0, math.ceil(newTat - nowMs))
        return { 1, remaining, 0, resetAfterMs }
        """);

    private IDatabase Database => connectionMultiplexer.GetDatabase();

    public async Task<RateLimitResultDto> CheckAsync(
        string policyName,
        string subjectKey,
        int limit,
        int windowSeconds,
        int burst,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(subjectKey);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(windowSeconds, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(burst, 0);
        cancellationToken.ThrowIfCancellationRequested();

        var redisKey = RedisSchemaKey.RateLimit(policyName, subjectKey);
        var emissionIntervalMs = Math.Max(1d, (windowSeconds * 1000d) / limit);
        var burstOffsetMs = emissionIntervalMs * burst;

        var raw = (RedisResult[]?)await Database.ScriptEvaluateAsync(
            GcraScript,
            new
            {
                key = (RedisKey)redisKey,
                emissionIntervalMs,
                burstOffsetMs
            });

        if (raw is not { Length: >= 4 })
            throw new InvalidOperationException("GCRA rate-limiter Lua script returned an unexpected result.");

        var allowed = (long)raw[0] == 1;
        var remaining = (int)Math.Clamp((long)raw[1], 0, int.MaxValue);
        var retryAfterSeconds = allowed ? 0 : (int)Math.Max(1L, (long)Math.Ceiling((long)raw[2] / 1000d));
        var resetAfterSeconds = (int)Math.Max(0L, (long)Math.Ceiling((long)raw[3] / 1000d));

        return new RateLimitResultDto(allowed, remaining, retryAfterSeconds, resetAfterSeconds);
    }
}