using Ekip.Application.Caching;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Services.Auth;

internal sealed class UserSessionIssuer(
    IUserDeviceSessionRepository sessionRepository,
    ITokenService tokenService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IUserSessionIssuer
{
    private static readonly TimeSpan DeviceLockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<AuthTokensDto>> IssueForExistingUserAsync(
        Guid userId,
        DeviceLoginContext device,
        Error lockBusyError,
        Func<DateTime, CancellationToken, Task<Result>>? beforeSessionMutation = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedDeviceId = device.DeviceId.Trim();
        var lockKey = RedisSchemaKey.LoginDeviceLock(userId, normalizedDeviceId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, DeviceLockTtl, cancellationToken))
            return lockBusyError;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                if (beforeSessionMutation is not null)
                {
                    var mutationResult = await beforeSessionMutation(utcNow, ct);
                    if (mutationResult.IsFailure)
                        return Result.Failure<AuthTokensDto>(mutationResult.Error);
                }

                var refreshToken = tokenService.GenerateRefreshToken(utcNow);

                var session = await sessionRepository.GetByUserAndDeviceForUpdateAsync(
                    userId,
                    normalizedDeviceId,
                    ct);

                if (session is null)
                {
                    var createResult = UserDeviceSession.Create(
                        userId: userId,
                        deviceId: normalizedDeviceId,
                        deviceType: device.DeviceType,
                        refreshTokenHash: refreshToken.TokenHash,
                        expiresAtUtc: refreshToken.ExpiresAtUtc,
                        utcNow: utcNow,
                        deviceName: device.DeviceName,
                        appVersion: device.AppVersion,
                        fcmPushToken: device.FcmPushToken,
                        ipAddress: device.IpAddress);

                    if (createResult.IsFailure)
                        return createResult.Error;

                    session = createResult.Value;
                    sessionRepository.Add(session);
                }
                else
                {
                    var reactivateResult = session.ReactivateForLogin(
                        deviceType: device.DeviceType,
                        newRefreshTokenHash: refreshToken.TokenHash,
                        newExpiresAtUtc: refreshToken.ExpiresAtUtc,
                        utcNow: utcNow,
                        deviceName: device.DeviceName,
                        appVersion: device.AppVersion,
                        fcmPushToken: device.FcmPushToken,
                        ipAddress: device.IpAddress);

                    if (reactivateResult.IsFailure)
                        return reactivateResult.Error;
                }

                await unitOfWork.SaveChangesAsync(ct);

                var accessToken = tokenService.GenerateAccessToken(
                    userId,
                    session.Id,
                    session.TokenVersion,
                    utcNow);

                return Result.Success(new AuthTokensDto(
                    UserId: userId,
                    SessionId: session.Id,
                    AccessToken: accessToken.Token,
                    AccessTokenExpiresAtUtc: accessToken.ExpiresAtUtc,
                    RefreshToken: refreshToken.RawToken,
                    RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
                    TokenVersion: session.TokenVersion));
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    public Result<AuthTokensDto> CreateInitialSession(
        Guid userId,
        DeviceLoginContext device,
        DateTime utcNow)
    {
        var refreshToken = tokenService.GenerateRefreshToken(utcNow);

        var sessionResult = UserDeviceSession.Create(
            userId: userId,
            deviceId: device.DeviceId.Trim(),
            deviceType: device.DeviceType,
            refreshTokenHash: refreshToken.TokenHash,
            expiresAtUtc: refreshToken.ExpiresAtUtc,
            utcNow: utcNow,
            deviceName: device.DeviceName,
            appVersion: device.AppVersion,
            fcmPushToken: device.FcmPushToken,
            ipAddress: device.IpAddress);

        if (sessionResult.IsFailure)
            return sessionResult.Error;

        var session = sessionResult.Value;
        sessionRepository.Add(session);

        var accessToken = tokenService.GenerateAccessToken(
            userId,
            session.Id,
            session.TokenVersion,
            utcNow);

        return new AuthTokensDto(
            UserId: userId,
            SessionId: session.Id,
            AccessToken: accessToken.Token,
            AccessTokenExpiresAtUtc: accessToken.ExpiresAtUtc,
            RefreshToken: refreshToken.RawToken,
            RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
            TokenVersion: session.TokenVersion);
    }
}