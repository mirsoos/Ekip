namespace Ekip.Application.DTOs.User;

public sealed record AuthTokensDto(
    Guid UserId,
    Guid SessionId,
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    int TokenVersion);