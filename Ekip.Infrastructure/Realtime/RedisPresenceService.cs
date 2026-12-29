using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using StackExchange.Redis;

namespace Ekip.Infrastructure.Realtime;

internal sealed class RedisPresenceService(IConnectionMultiplexer connectionMultiplexer) : IPresenceService
{
    private static readonly TimeSpan PresenceTtl = TimeSpan.FromSeconds(90);

    private IDatabase Database => connectionMultiplexer.GetDatabase();

    public async Task TrackConnectedAsync(
        Guid userId,
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = RedisSchemaKey.OnlinePresence(userId);

        var batch = Database.CreateBatch();
        var t1 = batch.SetAddAsync(key, connectionId);
        var t2 = batch.KeyExpireAsync(key, PresenceTtl);
        batch.Execute();

        await Task.WhenAll(t1, t2);
    }

    public async Task<bool> TrackDisconnectedAsync(
        Guid userId,
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = RedisSchemaKey.OnlinePresence(userId);

        await Database.SetRemoveAsync(key, connectionId);
        var remaining = await Database.SetLengthAsync(key);
        return remaining == 0;
    }

    public async Task<bool> IsOnlineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Database.KeyExistsAsync(RedisSchemaKey.OnlinePresence(userId));
    }
}