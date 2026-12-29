using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.User;

internal sealed class UserDeviceSessionRepository(EkipDbContext dbContext) : IUserDeviceSessionRepository
{
    public Task<UserDeviceSession?> GetByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserDeviceSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
    }

    public async Task<UserDeviceSession?> GetByUserAndDeviceForUpdateAsync(
        Guid userId,
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_device_session WHERE user_id = {userId} AND device_id = {deviceId} FOR UPDATE",
            cancellationToken);

        return await dbContext.UserDeviceSessions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.DeviceId == deviceId, cancellationToken);
    }

    public Task<int> ClearPushTokenAsync(
        string pushToken,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserDeviceSessions
            .AsNoTracking()
            .Where(s => s.FcmPushToken == pushToken)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.FcmPushToken, (string?)null)
                .SetProperty(s => s.UpdatedAtUtc, utcNow),
                cancellationToken);
    }

    public async Task<UserDeviceSession?> GetByRefreshTokenHashForUpdateAsync(
        string refreshTokenHash,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_device_session WHERE refresh_token_hash = {refreshTokenHash} FOR UPDATE",
            cancellationToken);

        return await dbContext.UserDeviceSessions
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == refreshTokenHash, cancellationToken);
    }

    public Task<UserDeviceSession?> GetByPreviousRefreshTokenHashAsync(
        string previousRefreshTokenHash,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserDeviceSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.PreviousRefreshTokenHash == previousRefreshTokenHash, cancellationToken);
    }

    public Task<int> RevokeAllActiveByUserIdAsync(
        Guid userId,
        SessionRevokeReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserDeviceSessions
            .Where(s => s.UserId == userId && !s.IsRevoked)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.IsRevoked, true)
                .SetProperty(s => s.RevokedAtUtc, utcNow)
                .SetProperty(s => s.RevokedReason, reason)
                .SetProperty(s => s.TokenVersion, s => s.TokenVersion + 1)
                .SetProperty(s => s.UpdatedAtUtc, utcNow)
                .SetProperty(s => s.FcmPushToken, (string?)null),
                cancellationToken);
    }

    public void Add(UserDeviceSession session)
    {
        dbContext.UserDeviceSessions.Add(session);
    }

    public Task<int> RevokeOtherActiveByUserIdAsync(
        Guid userId,
        Guid excludeSessionId,
        SessionRevokeReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserDeviceSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.Id != excludeSessionId && !s.IsRevoked)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.IsRevoked, true)
                .SetProperty(s => s.RevokedAtUtc, utcNow)
                .SetProperty(s => s.RevokedReason, reason)
                .SetProperty(s => s.TokenVersion, s => s.TokenVersion + 1)
                .SetProperty(s => s.UpdatedAtUtc, utcNow)
                .SetProperty(s => s.FcmPushToken, (string?)null),
                cancellationToken);
    }
}