using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.DTOs.Admin;
public sealed record AdminAuthTokensDto(
    Guid AdminId,
    Guid SessionId,
    AdminRole Role,
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    int TokenVersion,
    bool RequiresTwoFactorSetup);