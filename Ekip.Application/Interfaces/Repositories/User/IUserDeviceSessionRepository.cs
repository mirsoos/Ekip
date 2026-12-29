using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Interfaces.Repositories.User;

public interface IUserDeviceSessionRepository
{
    Task<UserDeviceSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<UserDeviceSession?> GetByUserAndDeviceForUpdateAsync(
        Guid userId,
        string deviceId,
        CancellationToken cancellationToken = default);

    Task<UserDeviceSession?> GetByRefreshTokenHashForUpdateAsync(
        string refreshTokenHash,
        CancellationToken cancellationToken = default);

    Task<UserDeviceSession?> GetByPreviousRefreshTokenHashAsync(
        string previousRefreshTokenHash,
        CancellationToken cancellationToken = default);

    Task<int> RevokeAllActiveByUserIdAsync(
        Guid userId,
        SessionRevokeReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    void Add(UserDeviceSession session);

    Task<int> ClearPushTokenAsync(
        string pushToken,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task<int> RevokeOtherActiveByUserIdAsync(
        Guid userId,
        Guid excludeSessionId,
        SessionRevokeReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}