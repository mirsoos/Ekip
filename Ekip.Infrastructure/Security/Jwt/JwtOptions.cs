using System.Text;
using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.Security.Jwt;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public string SigningKey { get; init; } = string.Empty;
    public string RefreshTokenPepper { get; init; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; init; } = 15;
    public int RefreshTokenExpirationDays { get; init; } = 30;

    public static JwtOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var accessMinutes = int.TryParse(section[nameof(AccessTokenExpirationMinutes)], out var parsedMinutes)
            ? parsedMinutes
            : 15;

        var refreshDays = int.TryParse(section[nameof(RefreshTokenExpirationDays)], out var parsedDays)
            ? parsedDays
            : 30;

        var options = new JwtOptions
        {
            Issuer = section[nameof(Issuer)] ?? string.Empty,
            Audience = section[nameof(Audience)] ?? string.Empty,
            SigningKey = section[nameof(SigningKey)] ?? string.Empty,
            RefreshTokenPepper = section[nameof(RefreshTokenPepper)] ?? string.Empty,
            AccessTokenExpirationMinutes = accessMinutes,
            RefreshTokenExpirationDays = refreshDays
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer))
            throw new InvalidOperationException("Jwt:Issuer must be configured.");

        if (string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("Jwt:Audience must be configured.");

        if (string.IsNullOrWhiteSpace(SigningKey) || Encoding.UTF8.GetByteCount(SigningKey) < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes (256 bits).");

        if (string.IsNullOrWhiteSpace(RefreshTokenPepper) || Encoding.UTF8.GetByteCount(RefreshTokenPepper) < 32)
            throw new InvalidOperationException("Jwt:RefreshTokenPepper must be at least 32 bytes (256 bits).");

        if (AccessTokenExpirationMinutes <= 0)
            throw new InvalidOperationException("Jwt:AccessTokenExpirationMinutes must be greater than zero.");

        if (RefreshTokenExpirationDays <= 0)
            throw new InvalidOperationException("Jwt:RefreshTokenExpirationDays must be greater than zero.");
    }
}