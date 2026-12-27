using Ekip.Application.Caching;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Services.Auth;

internal sealed class RegistrationProofs(
    ICacheService cache, ITokenService tokens, TimeProvider clock)
{
    public async Task<bool> MatchesAsync(
        OtpChannel channel, string identifier, string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512)
            return false;

        var entry = await cache.GetAsync<RegisterOtpVerificationCacheEntry>(Key(token), ct);
        return entry is not null && entry.Channel == channel &&
            entry.Identifier == identifier && entry.ExpiresAtUtc > clock.GetUtcNow().UtcDateTime;
    }

    // Contact uniqueness is enforced at commit. A rejected registration can retry
    // with the same proof until it expires, e.g. after changing a taken username.
    public Task RemoveAsync(string token) => cache.RemoveAsync(Key(token), CancellationToken.None);

    private string Key(string token) =>
        RedisSchemaKey.RegisterOtpVerificationToken(tokens.HashOpaqueToken(token));
}
