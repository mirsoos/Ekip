using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.Interfaces;

public interface IAdminTokenService
{
    AccessTokenResult GenerateAccessToken(
        Guid adminId,
        Guid sessionId,
        AdminRole role,
        int tokenVersion,
        IReadOnlyCollection<string> permissions,
        bool isMfaVerified,
        DateTime utcNow);

    RefreshTokenResult GenerateRefreshToken(DateTime utcNow);

    string HashRefreshToken(string rawRefreshToken);
}