using Ekip.Application.Caching;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;

namespace Ekip.Application.Services.Auth;

internal sealed record PendingLogin(
    Guid UserId, DeviceLoginContext Device, VerifiedOAuthIdentityDto? OAuth,
    OtpChannel Channel, string Target, DateTime ExpiresAtUtc);

internal sealed class TwoFactorLogin(
    IOtpService otp, ITokenService tokens, ICacheService cache, TimeProvider clock)
{
    public async Task<Result<TwoFactorChallengeDto>> StartAsync(
        UserAccount account, DeviceLoginContext device, VerifiedOAuthIdentityDto? identity,
        CancellationToken ct)
    {
        var channel = account.PhoneNumber is null ? OtpChannel.Email : OtpChannel.Sms;
        var target = account.PhoneNumber?.Value ?? account.Email?.Value;
        if (target is null) return AuthErrors.TwoFactorTargetMissing;

        var ttl = otp.Policy.CodeExpiration;
        var ticket = tokens.GenerateOpaqueToken(ttl, clock.GetUtcNow().UtcDateTime);
        // Keep cooldown and attempt limits per account, and invalidate older challenges on resend.
        var sent = await otp.SendAsync(OtpPurpose.TwoFactor, channel, target,
            RedisSchemaKey.OtpLoginSecondFactor(account.Id), ct, ticket.TokenHash);
        if (sent.IsFailure) return sent.Error;

        var pending = new PendingLogin(account.Id, device, identity, channel, target, sent.Value.ExpiresAtUtc);
        await cache.SetAsync(RedisSchemaKey.LoginChallenge(ticket.TokenHash), pending, ttl, ct);
        return new TwoFactorChallengeDto(ticket.RawToken, channel, sent.Value);
    }

    public async Task<Result<PendingLogin>> ConsumeAsync(
        string token, string deviceId, string code, CancellationToken ct)
    {
        var hash = tokens.HashOpaqueToken(token);
        var key = RedisSchemaKey.LoginChallenge(hash);
        var pending = await cache.GetAsync<PendingLogin>(key, ct);
        if (pending is null || pending.Device.DeviceId != deviceId ||
            pending.ExpiresAtUtc <= clock.GetUtcNow().UtcDateTime)
            return AuthErrors.OtpInvalidOrExpired;

        var verified = await otp.VerifyAndConsumeAsync(
            RedisSchemaKey.OtpLoginSecondFactor(pending.UserId), code, ct, hash);
        if (verified.IsFailure) return verified.Error;
        await cache.RemoveAsync(key, CancellationToken.None);
        return pending;
    }
}
