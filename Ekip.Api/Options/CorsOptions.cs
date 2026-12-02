namespace Ekip.Api.Options;

public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "EkipCorsPolicy";

    public IReadOnlyList<string> AllowedOrigins { get; init; } = [];
    public IReadOnlyList<string> AllowedHeaders { get; init; } = [];
    public IReadOnlyList<string> ExposedHeaders { get; init; } = [];
    public bool AllowCredentials { get; init; }
    public int PreflightMaxAgeMinutes { get; init; } = 10;

    public static CorsOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var origins = ReadStringList(section.GetSection(nameof(AllowedOrigins)))
            .Select(o => o.TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var allowedHeaders = ReadStringList(section.GetSection(nameof(AllowedHeaders)));
        var exposedHeaders = ReadStringList(section.GetSection(nameof(ExposedHeaders)));

        var allowCredentials = bool.TryParse(section[nameof(AllowCredentials)], out var parsedCreds) && parsedCreds;
        var preflightMinutes = int.TryParse(section[nameof(PreflightMaxAgeMinutes)], out var parsedMaxAge)
            ? parsedMaxAge
            : 10;

        var options = new CorsOptions
        {
            AllowedOrigins = origins,
            AllowedHeaders = allowedHeaders,
            ExposedHeaders = exposedHeaders,
            AllowCredentials = allowCredentials,
            PreflightMaxAgeMinutes = preflightMinutes
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (AllowedOrigins.Count == 0)
            throw new InvalidOperationException("Cors:AllowedOrigins must contain at least one explicit origin.");

        foreach (var origin in AllowedOrigins)
        {
            if (origin == "*" ||
                !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment) ||
                uri.AbsolutePath != "/")
            {
                throw new InvalidOperationException(
                    $"Cors:AllowedOrigins contains invalid origin '{origin}'. Provide explicit scheme://host[:port] without path or wildcard.");
            }
        }

        if (AllowedHeaders.Count == 0)
            throw new InvalidOperationException("Cors:AllowedHeaders must contain at least one header.");

        if (ExposedHeaders.Count == 0)
            throw new InvalidOperationException("Cors:ExposedHeaders must contain at least one header.");

        if (PreflightMaxAgeMinutes is < 1 or > 1440)
            throw new InvalidOperationException("Cors:PreflightMaxAgeMinutes must be between 1 and 1440.");
    }

    private static List<string> ReadStringList(IConfigurationSection section) =>
        section.GetChildren()
            .Select(c => c.Value?.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}