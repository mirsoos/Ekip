using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Admin;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ekip.Infrastructure.Security.Jwt;

internal sealed class AdminJwtTokenService : IAdminTokenService
{
    private const int RefreshTokenSizeBytes = 32;
    private const int StackAllocMaxBytes = 512;

    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly SigningCredentials _signingCredentials;
    private readonly byte[] _pepperBytes;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _accessTokenExpirationMinutes;
    private readonly int _refreshTokenExpirationHours;

    public AdminJwtTokenService(AdminJwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _issuer = options.Issuer;
        _audience = options.Audience;
        _accessTokenExpirationMinutes = options.AccessTokenExpirationMinutes;
        _refreshTokenExpirationHours = options.RefreshTokenExpirationHours;

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
        _signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        _pepperBytes = Encoding.UTF8.GetBytes(options.RefreshTokenPepper);
    }

    public AccessTokenResult GenerateAccessToken(
        Guid adminId,
        Guid sessionId,
        AdminRole role,
        int tokenVersion,
        IReadOnlyCollection<string> permissions,
        bool isMfaVerified,
        DateTime utcNow)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (sessionId == Guid.Empty)
            throw new ArgumentException("SessionId cannot be empty.", nameof(sessionId));

        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), "Invalid AdminRole.");

        if (tokenVersion <= 0)
            throw new ArgumentOutOfRangeException(nameof(tokenVersion), "TokenVersion must be positive.");

        var expiresAtUtc = utcNow.AddMinutes(_accessTokenExpirationMinutes);

        var claims = new Dictionary<string, object>(8, StringComparer.Ordinal)
        {
            [JwtRegisteredClaimNames.Sub] = adminId.ToString("D"),
            [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7().ToString("D"),
            [JwtRegisteredClaimNames.Sid] = sessionId.ToString("D"),
            ["actor_type"] = "admin",
            ["role"] = role.ToString(),
            ["token_version"] = tokenVersion,
            ["mfa_verified"] = isMfaVerified ? "true" : "false",
        };

        if (permissions is { Count: > 0 })
            claims["perm"] = permissions.ToArray();

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            NotBefore = utcNow,
            IssuedAt = utcNow,
            Expires = expiresAtUtc,
            SigningCredentials = _signingCredentials,
            Claims = claims
        };

        var token = _tokenHandler.CreateToken(descriptor);
        return new AccessTokenResult(token, expiresAtUtc);
    }

    public RefreshTokenResult GenerateRefreshToken(DateTime utcNow)
    {
        Span<byte> randomBytes = stackalloc byte[RefreshTokenSizeBytes];
        RandomNumberGenerator.Fill(randomBytes);

        var rawToken = Base64Url.EncodeToString(randomBytes);
        var tokenHash = HashRefreshToken(rawToken);
        var expiresAtUtc = utcNow.AddHours(_refreshTokenExpirationHours);

        return new RefreshTokenResult(rawToken, tokenHash, expiresAtUtc);
    }

    public string HashRefreshToken(string rawRefreshToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawRefreshToken);

        var trimmed = rawRefreshToken.AsSpan().Trim();
        var maxByteCount = Encoding.UTF8.GetMaxByteCount(trimmed.Length);

        Span<byte> hashBuffer = stackalloc byte[HMACSHA256.HashSizeInBytes];

        if (maxByteCount <= StackAllocMaxBytes)
        {
            Span<byte> inputBuffer = stackalloc byte[maxByteCount];
            var written = Encoding.UTF8.GetBytes(trimmed, inputBuffer);
            HMACSHA256.HashData(_pepperBytes, inputBuffer[..written], hashBuffer);
        }
        else
        {
            var inputBytes = Encoding.UTF8.GetBytes(trimmed.ToString());
            HMACSHA256.HashData(_pepperBytes, inputBytes, hashBuffer);
        }

        return Convert.ToHexStringLower(hashBuffer);
    }
}