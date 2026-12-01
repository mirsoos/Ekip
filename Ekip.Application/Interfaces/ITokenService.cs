using Ekip.Application.DTOs.User;

namespace Ekip.Application.Interfaces;

public sealed record AccessTokenResult(
    string Token,
    DateTime ExpiresAtUtc);

public sealed record RefreshTokenResult(
    string RawToken,
    string TokenHash,
    DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessTokenResult GenerateAccessToken(
        Guid userId,
        Guid sessionId,
        int tokenVersion,
        DateTime utcNow);

    RefreshTokenResult GenerateRefreshToken(DateTime utcNow);
    OpaqueTokenResult GenerateOpaqueToken(TimeSpan ttl, DateTime utcNow);

    string HashOpaqueToken(string rawToken);

    string HashRefreshToken(string rawRefreshToken);
}