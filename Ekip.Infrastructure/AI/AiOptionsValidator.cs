using Ekip.Domain.Entities.AI;
using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.AI;

public sealed class AiOptionsValidator : IValidateOptions<AiOptions>
{
    public ValidateOptionsResult Validate(string? name, AiOptions options)
    {
        var failures = new List<string>();

        if (!Enum.IsDefined(options.Provider))
            failures.Add("Ai:Provider is invalid.");

        if (options.Embedding.Dimensions != EkipSemanticVector.VectorDimensions)
            failures.Add($"Ai:Embedding:Dimensions must be {EkipSemanticVector.VectorDimensions} to match pgvector.");

        if (options.Provider == AiProviderMode.OpenAiCompatible)
        {
            ValidateEndpoint(options, options.Chat, "Ai:Chat", maxTimeoutSeconds: 40, failures);
            ValidateEndpoint(options, options.Memory, "Ai:Memory", maxTimeoutSeconds: 60, failures);

            ValidateUri(options.ResolveBaseUrl(options.Embedding.BaseUrl), "Ai:Embedding:BaseUrl", failures);

            if (string.IsNullOrWhiteSpace(options.ResolveApiKey(options.Embedding.ApiKey)))
                failures.Add("Ai:Embedding:ApiKey (or Ai:ApiKey) must be configured.");

            if (string.IsNullOrWhiteSpace(options.Embedding.Model))
                failures.Add("Ai:Embedding:Model must be configured.");

            if (options.Embedding.TimeoutSeconds is < 3 or > 60)
                failures.Add("Ai:Embedding:TimeoutSeconds must be between 3 and 60.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateEndpoint(
        AiOptions root,
        AiEndpointOptions endpoint,
        string prefix,
        int maxTimeoutSeconds,
        List<string> failures)
    {
        ValidateUri(root.ResolveBaseUrl(endpoint.BaseUrl), $"{prefix}:BaseUrl", failures);

        if (string.IsNullOrWhiteSpace(root.ResolveApiKey(endpoint.ApiKey)))
            failures.Add($"{prefix}:ApiKey (or Ai:ApiKey) must be configured.");

        if (string.IsNullOrWhiteSpace(endpoint.Model))
            failures.Add($"{prefix}:Model must be configured.");

        if (endpoint.MaxOutputTokens is < 50 or > 4000)
            failures.Add($"{prefix}:MaxOutputTokens must be between 50 and 4000.");

        if (endpoint.Temperature is < 0.0 or > 2.0)
            failures.Add($"{prefix}:Temperature must be between 0 and 2.");

        if (endpoint.TimeoutSeconds < 3 || endpoint.TimeoutSeconds > maxTimeoutSeconds)
            failures.Add($"{prefix}:TimeoutSeconds must be between 3 and {maxTimeoutSeconds}.");
    }

    private static void ValidateUri(string value, string key, List<string> failures)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            failures.Add($"{key} must be a valid HTTP/HTTPS URI.");
        }
    }
}