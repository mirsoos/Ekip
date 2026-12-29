using System.Buffers;
using Ekip.Domain.Enums.Media;
using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.Storage;

public sealed class ObjectStorageOptions
{
    public const string SectionName = "ObjectStorage";

    private static readonly SearchValues<char> AllowedBucketNameChars =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789-");
    public IReadOnlyList<string> CorsAllowedOrigins { get; init; } = [];
    public string ServiceUrl { get; init; } = string.Empty;
    public string PublicServiceUrl { get; init; } = string.Empty;
    public string? PublicCdnBaseUrl { get; init; }
    public string AccessKey { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
    public string Region { get; init; } = "us-east-1";
    public bool ForcePathStyle { get; init; } = true;
    public bool AutoCreateBuckets { get; init; }
    public string PrivateBucketName { get; init; } = string.Empty;
    public string PublicBucketName { get; init; } = string.Empty;
    public int PresignedUploadExpiryMinutes { get; init; } = 5;
    public int PresignedReadExpiryMinutes { get; init; } = 5;
    public int AiScanReadExpiryMinutes { get; init; } = 2;
    public IReadOnlyDictionary<MediaUsageContext, MediaContextUploadRule> ContextRules { get; init; } =
        new Dictionary<MediaUsageContext, MediaContextUploadRule>();

    public static ObjectStorageOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var serviceUrl = section[nameof(ServiceUrl)]?.Trim() ?? string.Empty;
        var publicServiceUrl = section[nameof(PublicServiceUrl)]?.Trim();
        var publicCdnBaseUrl = section[nameof(PublicCdnBaseUrl)]?.Trim();

        var forcePathStyle = !bool.TryParse(section[nameof(ForcePathStyle)], out var parsedForcePathStyle) || parsedForcePathStyle;
        var autoCreateBuckets = bool.TryParse(section[nameof(AutoCreateBuckets)], out var parsedAutoCreate) && parsedAutoCreate;

        var uploadMinutes = int.TryParse(section[nameof(PresignedUploadExpiryMinutes)], out var parsedUploadMin)
            ? parsedUploadMin
            : 5;

        var readMinutes = int.TryParse(section[nameof(PresignedReadExpiryMinutes)], out var parsedReadMin)
            ? parsedReadMin
            : 5;

        var aiScanMinutes = int.TryParse(section[nameof(AiScanReadExpiryMinutes)], out var parsedAiMin)
            ? parsedAiMin
            : 2;

        var rulesSection = section.GetSection(nameof(ContextRules));
        var rules = new Dictionary<MediaUsageContext, MediaContextUploadRule>();

        foreach (var child in rulesSection.GetChildren())
        {
            if (!Enum.TryParse<MediaUsageContext>(child.Key, ignoreCase: true, out var usageContext) ||
                !Enum.IsDefined(usageContext))
            {
                throw new InvalidOperationException(
                    $"ObjectStorage:ContextRules contains invalid MediaUsageContext '{child.Key}'.");
            }

            var maxBytes = long.TryParse(child[nameof(MediaContextUploadRule.MaxFileSizeBytes)], out var parsedMaxBytes)
                ? parsedMaxBytes
                : 0;

            var allowedTypes = child.GetSection(nameof(MediaContextUploadRule.AllowedContentTypes))
                .GetChildren()
                .Select(c => c.Value?.Trim().ToLowerInvariant())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            rules[usageContext] = new MediaContextUploadRule
            {
                MaxFileSizeBytes = maxBytes,
                AllowedContentTypes = allowedTypes
            };
        }

        var corsOriginsSection = section.GetSection(nameof(CorsAllowedOrigins));
        if (!corsOriginsSection.Exists())
            corsOriginsSection = configuration.GetSection("Cors:AllowedOrigins");

        var corsAllowedOrigins = corsOriginsSection
            .GetChildren()
            .Select(c => c.Value?.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var options = new ObjectStorageOptions
        {
            ServiceUrl = serviceUrl,
            PublicServiceUrl = string.IsNullOrWhiteSpace(publicServiceUrl) ? serviceUrl : publicServiceUrl,
            PublicCdnBaseUrl = string.IsNullOrWhiteSpace(publicCdnBaseUrl) ? null : publicCdnBaseUrl.TrimEnd('/'),
            AccessKey = section[nameof(AccessKey)]?.Trim() ?? string.Empty,
            SecretKey = section[nameof(SecretKey)]?.Trim() ?? string.Empty,
            Region = string.IsNullOrWhiteSpace(section[nameof(Region)]) ? "us-east-1" : section[nameof(Region)]!.Trim(),
            ForcePathStyle = forcePathStyle,
            AutoCreateBuckets = autoCreateBuckets,
            PrivateBucketName = section[nameof(PrivateBucketName)]?.Trim().ToLowerInvariant() ?? string.Empty,
            PublicBucketName = section[nameof(PublicBucketName)]?.Trim().ToLowerInvariant() ?? string.Empty,
            PresignedUploadExpiryMinutes = uploadMinutes,
            PresignedReadExpiryMinutes = readMinutes,
            AiScanReadExpiryMinutes = aiScanMinutes,
            ContextRules = rules,
            CorsAllowedOrigins = corsAllowedOrigins,
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (!TryValidateHttpUri(ServiceUrl))
            throw new InvalidOperationException("ObjectStorage:ServiceUrl must be a valid absolute HTTP/HTTPS URI.");

        if (!TryValidateHttpUri(PublicServiceUrl))
            throw new InvalidOperationException("ObjectStorage:PublicServiceUrl must be a valid absolute HTTP/HTTPS URI.");

        if (PublicCdnBaseUrl is not null && !TryValidateHttpUri(PublicCdnBaseUrl))
            throw new InvalidOperationException("ObjectStorage:PublicCdnBaseUrl must be a valid absolute HTTP/HTTPS URI.");

        if (string.IsNullOrWhiteSpace(AccessKey))
            throw new InvalidOperationException("ObjectStorage:AccessKey must be configured.");

        if (string.IsNullOrWhiteSpace(SecretKey))
            throw new InvalidOperationException("ObjectStorage:SecretKey must be configured.");

        ValidateBucketName(PrivateBucketName, nameof(PrivateBucketName));
        ValidateBucketName(PublicBucketName, nameof(PublicBucketName));

        if (string.Equals(PrivateBucketName, PublicBucketName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ObjectStorage:PrivateBucketName and PublicBucketName must be different.");

        if (PresignedUploadExpiryMinutes is <= 0 or > 60)
            throw new InvalidOperationException("ObjectStorage:PresignedUploadExpiryMinutes must be between 1 and 60.");

        if (PresignedReadExpiryMinutes is <= 0 or > 60)
            throw new InvalidOperationException("ObjectStorage:PresignedReadExpiryMinutes must be between 1 and 60.");

        if (AiScanReadExpiryMinutes is <= 0 or > 15)
            throw new InvalidOperationException("ObjectStorage:AiScanReadExpiryMinutes must be between 1 and 15.");

        foreach (var usageContext in Enum.GetValues<MediaUsageContext>())
        {
            if (!ContextRules.TryGetValue(usageContext, out var rule))
                throw new InvalidOperationException($"ObjectStorage:ContextRules is missing rule for '{usageContext}'.");

            if (rule.MaxFileSizeBytes <= 0)
                throw new InvalidOperationException($"ObjectStorage:ContextRules:{usageContext}:MaxFileSizeBytes must be positive.");

            if (rule.AllowedContentTypes.Count == 0)
                throw new InvalidOperationException($"ObjectStorage:ContextRules:{usageContext}:AllowedContentTypes must contain at least one MIME type.");
        }
    }

    private static bool TryValidateHttpUri(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;

        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateBucketName(string bucketName, string settingName)
    {
        if (string.IsNullOrWhiteSpace(bucketName) ||
            bucketName.Length is < 3 or > 63 ||
            bucketName.AsSpan().ContainsAnyExcept(AllowedBucketNameChars) ||
            bucketName[0] == '-' ||
            bucketName[^1] == '-')
        {
            throw new InvalidOperationException(
                $"ObjectStorage:{settingName} must be 3-63 lowercase ASCII letters, digits, or hyphens.");
        }
    }
}