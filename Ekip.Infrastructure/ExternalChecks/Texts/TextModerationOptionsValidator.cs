using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.ExternalChecks.Text;

public sealed class TextModerationOptionsValidator : IValidateOptions<TextModerationOptions>
{
    public ValidateOptionsResult Validate(string? name, TextModerationOptions options)
    {
        var failures = new List<string>();

        if (!Enum.IsDefined(options.Provider))
            failures.Add("TextModeration:Provider is invalid.");

        if (options.ApproveThreshold < 0m ||
            options.RejectThreshold > 1m ||
            options.ApproveThreshold > options.RejectThreshold)
        {
            failures.Add("TextModeration thresholds must satisfy 0 <= ApproveThreshold <= RejectThreshold <= 1.");
        }

        if (options.TimeoutSeconds is < 3 or > 60)
            failures.Add("TextModeration:TimeoutSeconds must be between 3 and 60.");

        if (options.Provider != TextModerationProviderMode.Deterministic)
        {
            if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                failures.Add("TextModeration:Endpoint must be a valid HTTP/HTTPS URI.");
            }

            if (string.IsNullOrWhiteSpace(options.ApiKey))
                failures.Add("TextModeration:ApiKey must be configured.");

            if (string.IsNullOrWhiteSpace(options.Model))
                failures.Add("TextModeration:Model must be configured.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}