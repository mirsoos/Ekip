namespace Ekip.Application.Interfaces;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task<long> IncrementAsync(
        string key,
        TimeSpan? expirationIfNew = null,
        CancellationToken cancellationToken = default);

    Task<long?> GetCounterAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<(bool Allowed, long CurrentCount)> TryIncrementWithLimitAsync(
        string key,
        long limit,
        long seedIfMissing,
        TimeSpan expirationIfNew,
        CancellationToken cancellationToken = default);

    Task<long> DecrementFloorZeroAsync(
        string key,
        CancellationToken cancellationToken = default);
}