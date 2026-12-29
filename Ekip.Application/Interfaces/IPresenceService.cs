namespace Ekip.Application.Interfaces;

public interface IPresenceService
{
    Task TrackConnectedAsync(
        Guid userId,
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<bool> TrackDisconnectedAsync(
        Guid userId,
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<bool> IsOnlineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}