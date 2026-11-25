using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.AdminRefreshToken;

internal sealed class AdminRefreshTokenCommandHandler(
    IAdminRepository adminRepository,
    IAdminTokenService adminTokenService,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AdminRefreshTokenCommand, AdminAuthTokensDto>
{
    private static readonly TimeSpan RefreshLockTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan MinimumUsedTokenCacheTtl = TimeSpan.FromMinutes(1);

    public async Task<Result<AdminAuthTokensDto>> Handle(
        AdminRefreshTokenCommand request,
        CancellationToken cancellationToken)
    {
        var tokenHash = adminTokenService.HashRefreshToken(request.RefreshToken);
        var lockKey = RedisSchemaKey.AdminRefreshTokenLock(tokenHash);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, RefreshLockTtl, cancellationToken))
            return AdminErrors.InvalidRefreshToken;

        try
        {
            var outcome = await TryRotateActiveSessionAsync(tokenHash, request.IpAddress, cancellationToken);

            if (outcome.SessionFound)
            {
                if (outcome.Result.IsSuccess && outcome.RotatedCacheInfo is not null)
                {
                    var info = outcome.RotatedCacheInfo;
                    var ttl = info.PreviousExpiresAtUtc - info.RotatedAtUtc;
                    if (ttl < MinimumUsedTokenCacheTtl)
                        ttl = MinimumUsedTokenCacheTtl;

                    await cacheService.SetAsync(
                        RedisSchemaKey.AdminUsedRefreshToken(info.OldTokenHash),
                        new UsedAdminTokenEntry(info.AdminId, info.SessionId),
                        ttl,
                        cancellationToken);
                }

                return outcome.Result;
            }

            var reusedTarget = await DetectTokenReuseAsync(tokenHash, cancellationToken);
            if (reusedTarget is null)
                return AdminErrors.InvalidRefreshToken;

            await HandleTokenReuseAsync(reusedTarget.AdminId, reusedTarget.SessionId, request.IpAddress, cancellationToken);
            return AdminErrors.TokenReuseDetected;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private Task<RotationOutcome> TryRotateActiveSessionAsync(
        string tokenHash,
        string ipAddress,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var session = await adminRepository.GetSessionByRefreshTokenHashForUpdateAsync(tokenHash, ct);
            if (session is null)
                return RotationOutcome.NotFound();

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (session.IsRevoked)
                return RotationOutcome.Failed(AdminErrors.SessionRevoked);

            if (session.ExpiresAtUtc <= utcNow)
                return RotationOutcome.Failed(AdminErrors.SessionExpired);

            var admin = await adminRepository.GetByIdAsync(session.AdminId, ct);
            if (admin is null || !admin.IsActive)
                return RotationOutcome.Failed(AdminErrors.AccountInactive);

            if (admin.IsLockedOutAt(utcNow))
                return RotationOutcome.Failed(AdminErrors.AccountLocked);

            if (!admin.IsIpAllowed(ipAddress))
            {
                session.Revoke(SessionRevokeReason.IpMismatch, utcNow);
                await unitOfWork.SaveChangesAsync(ct);
                return RotationOutcome.Failed(AdminErrors.IpNotAllowed);
            }

            var oldTokenHash = session.RefreshTokenHash;
            var oldExpiresAtUtc = session.ExpiresAtUtc;
            var newRefreshToken = adminTokenService.GenerateRefreshToken(utcNow);

            var rotateResult = session.RotateRefreshToken(
                newRefreshToken.TokenHash,
                ipAddress,
                newRefreshToken.ExpiresAtUtc,
                utcNow);

            if (rotateResult.IsFailure)
            {
                if (rotateResult.Error == AdminErrors.SessionIpMismatch)
                {
                    session.Revoke(SessionRevokeReason.IpMismatch, utcNow);
                    await unitOfWork.SaveChangesAsync(ct);
                }

                return RotationOutcome.Failed(rotateResult.Error);
            }

            await unitOfWork.SaveChangesAsync(ct);

            var accessToken = adminTokenService.GenerateAccessToken(
                adminId: admin.Id,
                sessionId: session.Id,
                role: admin.Role,
                tokenVersion: session.TokenVersion,
                permissions: admin.Permissions,
                isMfaVerified: admin.IsTwoFactorActivated,
                utcNow: utcNow);

            var dto = new AdminAuthTokensDto(
                AdminId: admin.Id,
                SessionId: session.Id,
                Role: admin.Role,
                AccessToken: accessToken.Token,
                AccessTokenExpiresAtUtc: accessToken.ExpiresAtUtc,
                RefreshToken: newRefreshToken.RawToken,
                RefreshTokenExpiresAtUtc: newRefreshToken.ExpiresAtUtc,
                TokenVersion: session.TokenVersion,
                RequiresTwoFactorSetup: !admin.IsTwoFactorActivated);

            return RotationOutcome.Succeeded(
                dto,
                new RotatedCacheInfo(admin.Id, session.Id, oldTokenHash, oldExpiresAtUtc, utcNow));
        }, cancellationToken);
    }

    private async Task<UsedAdminTokenEntry?> DetectTokenReuseAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        var cached = await cacheService.GetAsync<UsedAdminTokenEntry>(
            RedisSchemaKey.AdminUsedRefreshToken(tokenHash),
            cancellationToken);

        if (cached is not null)
            return cached;

        var fallbackSession = await adminRepository.GetSessionByPreviousRefreshTokenHashAsync(
            tokenHash,
            cancellationToken);

        return fallbackSession is not null
            ? new UsedAdminTokenEntry(fallbackSession.AdminId, fallbackSession.Id)
            : null;
    }

    private Task HandleTokenReuseAsync(
        Guid adminId,
        Guid sessionId,
        string ipAddress,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            await adminRepository.RevokeAllActiveSessionsByAdminIdAsync(
                adminId,
                SessionRevokeReason.TokenReuseDetected,
                utcNow,
                ct);

            var session = await adminRepository.GetSessionByIdAsync(sessionId, ct);
            if (session is not null)
            {
                session.ReportTokenReuse(ipAddress, utcNow);
                await unitOfWork.SaveChangesAsync(ct);
            }
        }, cancellationToken);
    }

    private sealed record UsedAdminTokenEntry(Guid AdminId, Guid SessionId);

    private sealed record RotatedCacheInfo(
        Guid AdminId,
        Guid SessionId,
        string OldTokenHash,
        DateTime PreviousExpiresAtUtc,
        DateTime RotatedAtUtc);

    private sealed record RotationOutcome(
        bool SessionFound,
        Result<AdminAuthTokensDto> Result,
        RotatedCacheInfo? RotatedCacheInfo)
    {
        public static RotationOutcome NotFound() => new(false, default, null);

        public static RotationOutcome Failed(Error error) =>
            new(true, Result<AdminAuthTokensDto>.Failure(error), null);

        public static RotationOutcome Succeeded(AdminAuthTokensDto dto, RotatedCacheInfo info) =>
            new(true, Result<AdminAuthTokensDto>.Success(dto), info);
    }
}