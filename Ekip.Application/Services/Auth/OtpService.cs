using Ekip.Application.Caching;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;

namespace Ekip.Application.Services.Auth;

internal sealed class OtpService(
    IOtpCodeGenerator otpCodeGenerator,
    ITokenService tokenService,
    ISmsSender smsSender,
    IEmailSender emailSender,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    TimeProvider timeProvider) : IOtpService
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public OtpPolicySnapshot Policy => otpCodeGenerator.Policy;

    public async Task<Result<OtpDispatchResultDto>> SendAsync(
        OtpPurpose purpose,
        OtpChannel channel,
        string targetIdentifier,
        string storageKey,
        CancellationToken cancellationToken = default,
        string? challengeHash = null)
    {
        var lockKey = RedisSchemaKey.OtpLock(storageKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return AuthErrors.OtpOperationInProgress;

        try
        {
            var cooldownKey = RedisSchemaKey.OtpCooldown(storageKey);
            var existingCooldown = await cacheService.GetAsync<DateTime?>(cooldownKey, cancellationToken);
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (existingCooldown.HasValue && existingCooldown.Value > utcNow)
                return AuthErrors.OtpCooldownActive;

            var code = otpCodeGenerator.GenerateCode();
            var policy = otpCodeGenerator.Policy;

            var deliveryResult = channel switch
            {
                OtpChannel.Sms => await smsSender.SendOtpAsync(targetIdentifier, code, purpose, cancellationToken),
                OtpChannel.Email => await emailSender.SendOtpAsync(targetIdentifier, code, purpose, policy.CodeExpiration, cancellationToken),
                _ => AuthErrors.InvalidOtpChannel
            };

            if (deliveryResult.IsFailure)
                return deliveryResult.Error;

            var expiresAtUtc = utcNow.Add(policy.CodeExpiration);
            var resendAtUtc = utcNow.Add(policy.ResendCooldown);
            var codeHash = tokenService.HashOpaqueToken(code);

            var entry = new OtpCacheEntry(
                CodeHash: codeHash,
                FailedAttempts: 0,
                ExpiresAtUtc: expiresAtUtc,
                ChallengeHash: challengeHash);

            await cacheService.SetAsync(storageKey, entry, policy.CodeExpiration, cancellationToken);
            await cacheService.SetAsync(cooldownKey, resendAtUtc, policy.ResendCooldown, cancellationToken);

            return new OtpDispatchResultDto(
                ExpiresAtUtc: expiresAtUtc,
                ResendAvailableAtUtc: resendAtUtc,
                RetryAfterSeconds: (int)Math.Ceiling(policy.ResendCooldown.TotalSeconds));
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    public async Task<Result> VerifyAndConsumeAsync(
        string storageKey,
        string code,
        CancellationToken cancellationToken = default,
        string? challengeHash = null)
    {
        var lockKey = RedisSchemaKey.OtpLock(storageKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return AuthErrors.OtpOperationInProgress;

        try
        {
            var entry = await cacheService.GetAsync<OtpCacheEntry>(storageKey, cancellationToken);
            if (entry is null || entry.ChallengeHash != challengeHash)
                return AuthErrors.OtpInvalidOrExpired;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            if (entry.ExpiresAtUtc <= utcNow)
            {
                await cacheService.RemoveAsync(storageKey, cancellationToken);
                return AuthErrors.OtpInvalidOrExpired;
            }

            var candidateHash = tokenService.HashOpaqueToken(code.Trim());
            if (!string.Equals(candidateHash, entry.CodeHash, StringComparison.Ordinal))
            {
                var nextAttempts = entry.FailedAttempts + 1;
                if (nextAttempts >= otpCodeGenerator.Policy.MaxVerifyAttempts)
                {
                    await cacheService.RemoveAsync(storageKey, cancellationToken);
                    return AuthErrors.OtpMaxAttemptsExceeded;
                }

                var remainingTtl = entry.ExpiresAtUtc - utcNow;
                if (remainingTtl > TimeSpan.Zero)
                {
                    var updated = entry with { FailedAttempts = nextAttempts };
                    await cacheService.SetAsync(storageKey, updated, remainingTtl, cancellationToken);
                }

                return AuthErrors.OtpInvalidOrExpired;
            }

            await cacheService.RemoveAsync(storageKey, cancellationToken);
            return Result.Success();
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    public OtpDispatchResultDto CreateNeutralDispatchResponse()
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var policy = otpCodeGenerator.Policy;
        return new OtpDispatchResultDto(
            ExpiresAtUtc: utcNow.Add(policy.CodeExpiration),
            ResendAvailableAtUtc: utcNow.Add(policy.ResendCooldown),
            RetryAfterSeconds: (int)Math.Ceiling(policy.ResendCooldown.TotalSeconds));
    }
}