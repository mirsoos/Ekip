using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.RefreshToken;

internal sealed class RefreshTokenCommandHandler(
    IUserRepository userRepository,
    IUserDeviceSessionRepository sessionRepository,
    ITokenService tokenService,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RefreshTokenCommand, AuthTokensDto>
{
    private static readonly TimeSpan RefreshLockTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan MinimumUsedTokenCacheTtl = TimeSpan.FromMinutes(1);

    public async Task<Result<AuthTokensDto>> Handle(
        RefreshTokenCommand request,
        CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);
        var lockKey = RedisSchemaKey.RefreshTokenLock(tokenHash);
        var ownerToken = Guid.NewGuid().ToString("N");

        var lockAcquired = await idempotencyService.TryAcquireLockAsync(
            lockKey,
            ownerToken,
            RefreshLockTtl,
            cancellationToken);

        if (!lockAcquired)
            return AuthErrors.InvalidRefreshToken;

        try
        {
            var rotationOutcome = await TryRotateActiveSessionAsync(
                tokenHash,
                request.IpAddress,
                cancellationToken);

            if (rotationOutcome.SessionFound)
            {
                if (rotationOutcome.Result.IsSuccess && rotationOutcome.RotatedCacheInfo is not null)
                {
                    var cacheInfo = rotationOutcome.RotatedCacheInfo;
                    var remainingTtl = cacheInfo.PreviousExpiresAtUtc - cacheInfo.RotatedAtUtc;
                    if (remainingTtl < MinimumUsedTokenCacheTtl)
                        remainingTtl = MinimumUsedTokenCacheTtl;

                    await cacheService.SetAsync(
                        RedisSchemaKey.UsedRefreshToken(cacheInfo.OldTokenHash),
                        new UsedRefreshTokenEntry(cacheInfo.UserId, cacheInfo.SessionId),
                        remainingTtl,
                        cancellationToken);
                }

                return rotationOutcome.Result;
            }

            // Session not found by current hash — check for RTR token reuse (Redis primary, DB fallback)
            var reusedTarget = await DetectTokenReuseAsync(tokenHash, cancellationToken);
            if (reusedTarget is null)
                return AuthErrors.InvalidRefreshToken;

            await HandleTokenReuseAsync(
                reusedTarget.UserId,
                reusedTarget.SessionId,
                request.IpAddress,
                cancellationToken);

            return AuthErrors.TokenReuseDetected;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private Task<RotationOutcome> TryRotateActiveSessionAsync(
        string tokenHash,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var session = await sessionRepository.GetByRefreshTokenHashForUpdateAsync(tokenHash, ct);
            if (session is null)
                return RotationOutcome.NotFound();

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (session.IsRevoked)
                return RotationOutcome.Failed(AuthErrors.SessionRevoked);

            if (session.ExpiresAtUtc <= utcNow)
                return RotationOutcome.Failed(AuthErrors.SessionExpired);

            var account = await userRepository.GetAccountByIdAsync(session.UserId, ct);
            if (account is null)
                return RotationOutcome.Failed(AuthErrors.InvalidCredentials);

            if (account.AccountStatus == UserAccountStatus.Suspended)
                return RotationOutcome.Failed(AuthErrors.AccountSuspended);

            if (account.AccountStatus == UserAccountStatus.Banned)
                return RotationOutcome.Failed(AuthErrors.AccountBanned);

            var oldTokenHash = session.RefreshTokenHash;
            var oldExpiresAtUtc = session.ExpiresAtUtc;
            var newRefreshToken = tokenService.GenerateRefreshToken(utcNow);

            var rotateResult = session.RotateRefreshToken(
                newRefreshToken.TokenHash,
                ipAddress,
                newRefreshToken.ExpiresAtUtc,
                utcNow);

            if (rotateResult.IsFailure)
                return RotationOutcome.Failed(rotateResult.Error);

            await unitOfWork.SaveChangesAsync(ct);

            var accessToken = tokenService.GenerateAccessToken(
                account.Id,
                session.Id,
                session.TokenVersion,
                utcNow);

            var dto = new AuthTokensDto(
                UserId: account.Id,
                SessionId: session.Id,
                AccessToken: accessToken.Token,
                AccessTokenExpiresAtUtc: accessToken.ExpiresAtUtc,
                RefreshToken: newRefreshToken.RawToken,
                RefreshTokenExpiresAtUtc: newRefreshToken.ExpiresAtUtc,
                TokenVersion: session.TokenVersion);

            return RotationOutcome.Succeeded(
                dto,
                new RotatedCacheInfo(account.Id, session.Id, oldTokenHash, oldExpiresAtUtc, utcNow));
        }, cancellationToken);
    }

    private async Task<UsedRefreshTokenEntry?> DetectTokenReuseAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        var cachedEntry = await cacheService.GetAsync<UsedRefreshTokenEntry>(
            RedisSchemaKey.UsedRefreshToken(tokenHash),
            cancellationToken);

        if (cachedEntry is not null)
            return cachedEntry;

        var fallbackSession = await sessionRepository.GetByPreviousRefreshTokenHashAsync(
            tokenHash,
            cancellationToken);

        return fallbackSession is not null
            ? new UsedRefreshTokenEntry(fallbackSession.UserId, fallbackSession.Id)
            : null;
    }

    private Task HandleTokenReuseAsync(
        Guid userId,
        Guid sessionId,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            await sessionRepository.RevokeAllActiveByUserIdAsync(
                userId,
                SessionRevokeReason.TokenReuseDetected,
                utcNow,
                ct);

            var session = await sessionRepository.GetByIdAsync(sessionId, ct);
            if (session is not null)
            {
                session.ReportTokenReuse(ipAddress, utcNow);
                await unitOfWork.SaveChangesAsync(ct);
            }
        }, cancellationToken);
    }

    private sealed record UsedRefreshTokenEntry(Guid UserId, Guid SessionId);

    private sealed record RotatedCacheInfo(
        Guid UserId,
        Guid SessionId,
        string OldTokenHash,
        DateTime PreviousExpiresAtUtc,
        DateTime RotatedAtUtc);

    private sealed record RotationOutcome(
        bool SessionFound,
        Result<AuthTokensDto> Result,
        RotatedCacheInfo? RotatedCacheInfo)
    {
        public static RotationOutcome NotFound() =>
            new(false, default, null);

        public static RotationOutcome Failed(Error error) =>
            new(true, Result<AuthTokensDto>.Failure(error), null);

        public static RotationOutcome Succeeded(AuthTokensDto dto, RotatedCacheInfo cacheInfo) =>
            new(true, Result<AuthTokensDto>.Success(dto), cacheInfo);
    }
}