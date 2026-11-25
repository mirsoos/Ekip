using System.Text;
using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.Security.Jwt;

public sealed class AdminJwtOptions
{
    public const string SectionName = "AdminJwt";

    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public string SigningKey { get; init; } = string.Empty;
    public string RefreshTokenPepper { get; init; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; init; } = 10;
    public int RefreshTokenExpirationHours { get; init; } = 24;

    public static AdminJwtOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var accessMinutes = int.TryParse(section[nameof(AccessTokenExpirationMinutes)], out var parsedMinutes)
            ? parsedMinutes
            : 10;

        var refreshHours = int.TryParse(section[nameof(RefreshTokenExpirationHours)], out var parsedHours)
            ? parsedHours
            : 24;

        var options = new AdminJwtOptions
        {
            Issuer = section[nameof(Issuer)] ?? string.Empty,
            Audience = section[nameof(Audience)] ?? string.Empty,
            SigningKey = section[nameof(SigningKey)] ?? string.Empty,
            RefreshTokenPepper = section[nameof(RefreshTokenPepper)] ?? string.Empty,
            AccessTokenExpirationMinutes = accessMinutes,
            RefreshTokenExpirationHours = refreshHours
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer))
            throw new InvalidOperationException("AdminJwt:Issuer must be configured.");

        if (string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("AdminJwt:Audience must be configured.");

        if (string.IsNullOrWhiteSpace(SigningKey) || Encoding.UTF8.GetByteCount(SigningKey) < 32)
            throw new InvalidOperationException("AdminJwt:SigningKey must be at least 32 bytes (256 bits).");

        if (string.IsNullOrWhiteSpace(RefreshTokenPepper) || Encoding.UTF8.GetByteCount(RefreshTokenPepper) < 32)
            throw new InvalidOperationException("AdminJwt:RefreshTokenPepper must be at least 32 bytes (256 bits).");

        if (AccessTokenExpirationMinutes <= 0)
            throw new InvalidOperationException("AdminJwt:AccessTokenExpirationMinutes must be greater than zero.");

        if (RefreshTokenExpirationHours <= 0)
            throw new InvalidOperationException("AdminJwt:RefreshTokenExpirationHours must be greater than zero.");
    }
}