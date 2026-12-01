using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Ekip.Infrastructure.Security.Jwt;

internal sealed class JwtTokenService : ITokenService
{
    private const int RefreshTokenSizeBytes = 32;
    private const int StackAllocMaxBytes = 512;

    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly SigningCredentials _signingCredentials;
    private readonly byte[] _pepperBytes;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _accessTokenExpirationMinutes;
    private readonly int _refreshTokenExpirationDays;

    public JwtTokenService(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _issuer = options.Issuer;
        _audience = options.Audience;
        _accessTokenExpirationMinutes = options.AccessTokenExpirationMinutes;
        _refreshTokenExpirationDays = options.RefreshTokenExpirationDays;

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
        _signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        _pepperBytes = Encoding.UTF8.GetBytes(options.RefreshTokenPepper);
    }

    public AccessTokenResult GenerateAccessToken(
        Guid userId,
        Guid sessionId,
        int tokenVersion,
        DateTime utcNow)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (sessionId == Guid.Empty)
            throw new ArgumentException("SessionId cannot be empty.", nameof(sessionId));

        if (tokenVersion <= 0)
            throw new ArgumentOutOfRangeException(nameof(tokenVersion), "TokenVersion must be positive.");

        var expiresAtUtc = utcNow.AddMinutes(_accessTokenExpirationMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            NotBefore = utcNow,
            IssuedAt = utcNow,
            Expires = expiresAtUtc,
            SigningCredentials = _signingCredentials,
            Claims = new Dictionary<string, object>(4, StringComparer.Ordinal)
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString("D"),
                [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7().ToString("D"),
                [JwtRegisteredClaimNames.Sid] = sessionId.ToString("D"),
                ["token_version"] = tokenVersion
            }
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
        var expiresAtUtc = utcNow.AddDays(_refreshTokenExpirationDays);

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

    public OpaqueTokenResult GenerateOpaqueToken(TimeSpan ttl, DateTime utcNow)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ttl, TimeSpan.Zero);

        Span<byte> randomBytes = stackalloc byte[RefreshTokenSizeBytes];
        RandomNumberGenerator.Fill(randomBytes);

        var rawToken = Base64Url.EncodeToString(randomBytes);
        var tokenHash = HashRefreshToken(rawToken);
        return new OpaqueTokenResult(rawToken, tokenHash, utcNow.Add(ttl));
    }

    public string HashOpaqueToken(string rawToken) => HashRefreshToken(rawToken);
}