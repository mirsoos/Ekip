using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.ExternalChecks.Images;

public sealed class NsfwModerationOptions
{
    public const string SectionName = "NsfwModeration";

    public NsfwScannerProvider Provider { get; init; } = NsfwScannerProvider.Deterministic;
    public decimal ApproveThreshold { get; init; } = 0.20m;
    public decimal RejectThreshold { get; init; } = 0.80m;
    public string OpenAiEndpoint { get; init; } = "https://api.openai.com/v1/moderations";
    public string OpenAiApiKey { get; init; } = string.Empty;
    public string OpenAiModel { get; init; } = "omni-moderation-latest";
    public int TimeoutSeconds { get; init; } = 15;

    public static NsfwModerationOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var providerRaw = section[nameof(Provider)]?.Trim();
        var provider = string.IsNullOrWhiteSpace(providerRaw)
            ? NsfwScannerProvider.Deterministic
            : Enum.TryParse<NsfwScannerProvider>(providerRaw, ignoreCase: true, out var parsedProvider)
                ? parsedProvider
                : throw new InvalidOperationException(
                    $"NsfwModeration:Provider '{providerRaw}' is invalid.");

        var approveThreshold = decimal.TryParse(
            section[nameof(ApproveThreshold)],
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsedApprove)
            ? parsedApprove
            : 0.20m;

        var rejectThreshold = decimal.TryParse(
            section[nameof(RejectThreshold)],
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsedReject)
            ? parsedReject
            : 0.80m;

        var timeoutSeconds = int.TryParse(section[nameof(TimeoutSeconds)], out var parsedTimeout)
            ? parsedTimeout
            : 15;

        var options = new NsfwModerationOptions
        {
            Provider = provider,
            ApproveThreshold = approveThreshold,
            RejectThreshold = rejectThreshold,
            OpenAiEndpoint = string.IsNullOrWhiteSpace(section[nameof(OpenAiEndpoint)])
                ? "https://api.openai.com/v1/moderations"
                : section[nameof(OpenAiEndpoint)]!.Trim(),
            OpenAiApiKey = section[nameof(OpenAiApiKey)]?.Trim() ?? string.Empty,
            OpenAiModel = string.IsNullOrWhiteSpace(section[nameof(OpenAiModel)])
                ? "omni-moderation-latest"
                : section[nameof(OpenAiModel)]!.Trim(),
            TimeoutSeconds = timeoutSeconds
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (!Enum.IsDefined(Provider))
            throw new InvalidOperationException("NsfwModeration:Provider is invalid.");

        if (ApproveThreshold < 0m || RejectThreshold > 1m || ApproveThreshold > RejectThreshold)
            throw new InvalidOperationException(
                "NsfwModeration thresholds must satisfy 0 <= ApproveThreshold <= RejectThreshold <= 1.");

        if (TimeoutSeconds is < 3 or > 120)
            throw new InvalidOperationException("NsfwModeration:TimeoutSeconds must be between 3 and 120.");

        if (Provider == NsfwScannerProvider.OpenAi)
        {
            if (!Uri.TryCreate(OpenAiEndpoint, UriKind.Absolute, out var uri) ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("NsfwModeration:OpenAiEndpoint must be a valid HTTP/HTTPS URI.");
            }

            if (string.IsNullOrWhiteSpace(OpenAiApiKey))
                throw new InvalidOperationException("NsfwModeration:OpenAiApiKey must be configured when Provider is OpenAi.");

            if (string.IsNullOrWhiteSpace(OpenAiModel))
                throw new InvalidOperationException("NsfwModeration:OpenAiModel must be configured when Provider is OpenAi.");
        }
    }
}