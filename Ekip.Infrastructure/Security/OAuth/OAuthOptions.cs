using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.Security.OAuth;

public sealed class OAuthOptions
{
    public const string SectionName = "OAuth";

    public int RegistrationTokenExpirationMinutes { get; init; } = 10;
    public OAuthValidationMode GoogleValidationMode { get; init; } = OAuthValidationMode.Deterministic;
    public IReadOnlyList<string> GoogleAllowedClientIds { get; init; } = [];
    public string GoogleJwksUri { get; init; } = "https://www.googleapis.com/oauth2/v3/certs";
    public IReadOnlyList<string> GoogleValidIssuers { get; init; } = ["https://accounts.google.com", "accounts.google.com"];
    public int JwksCacheMinutes { get; init; } = 60;
    public int TimeoutSeconds { get; init; } = 10;

    public static OAuthOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var googleSection = section.GetSection("Google");

        var regMinutes = int.TryParse(section[nameof(RegistrationTokenExpirationMinutes)], out var parsedReg)
            ? parsedReg
            : 10;

        var modeRaw = googleSection["ValidationMode"]?.Trim();
        var mode = string.IsNullOrWhiteSpace(modeRaw)
            ? OAuthValidationMode.Deterministic
            : Enum.TryParse<OAuthValidationMode>(modeRaw, ignoreCase: true, out var parsedMode)
                ? parsedMode
                : throw new InvalidOperationException($"OAuth:Google:ValidationMode '{modeRaw}' is invalid.");

        var clientIds = googleSection.GetSection("AllowedClientIds")
            .GetChildren()
            .Select(c => c.Value?.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var issuers = googleSection.GetSection("ValidIssuers")
            .GetChildren()
            .Select(c => c.Value?.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var jwksUri = string.IsNullOrWhiteSpace(googleSection["JwksUri"])
            ? "https://www.googleapis.com/oauth2/v3/certs"
            : googleSection["JwksUri"]!.Trim();

        var jwksCacheMinutes = int.TryParse(googleSection["JwksCacheMinutes"], out var parsedCache)
            ? parsedCache
            : 60;

        var timeoutSeconds = int.TryParse(googleSection["TimeoutSeconds"], out var parsedTimeout)
            ? parsedTimeout
            : 10;

        var options = new OAuthOptions
        {
            RegistrationTokenExpirationMinutes = regMinutes,
            GoogleValidationMode = mode,
            GoogleAllowedClientIds = clientIds,
            GoogleJwksUri = jwksUri,
            GoogleValidIssuers = issuers.Count > 0 ? issuers : ["https://accounts.google.com", "accounts.google.com"],
            JwksCacheMinutes = jwksCacheMinutes,
            TimeoutSeconds = timeoutSeconds
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (RegistrationTokenExpirationMinutes is < 1 or > 60)
            throw new InvalidOperationException("OAuth:RegistrationTokenExpirationMinutes must be between 1 and 60.");

        if (!Enum.IsDefined(GoogleValidationMode))
            throw new InvalidOperationException("OAuth:Google:ValidationMode is invalid.");

        if (JwksCacheMinutes is < 5 or > 1440)
            throw new InvalidOperationException("OAuth:Google:JwksCacheMinutes must be between 5 and 1440.");

        if (TimeoutSeconds is < 3 or > 60)
            throw new InvalidOperationException("OAuth:Google:TimeoutSeconds must be between 3 and 60.");

        if (!Uri.TryCreate(GoogleJwksUri, UriKind.Absolute, out var jwksUri) ||
            !string.Equals(jwksUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("OAuth:Google:JwksUri must be a valid HTTPS URI.");
        }

        if (GoogleValidationMode == OAuthValidationMode.Jwks && GoogleAllowedClientIds.Count == 0)
            throw new InvalidOperationException("OAuth:Google:AllowedClientIds must contain at least one ClientId when ValidationMode is Jwks.");
    }
}