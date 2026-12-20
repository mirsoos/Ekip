using Ekip.Domain.Entities.AI;

namespace Ekip.Infrastructure.AI;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public AiProviderMode Provider { get; set; } = AiProviderMode.Deterministic;
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string ApiKey { get; set; } = string.Empty;
    public string AppReferer { get; set; } = string.Empty;
    public string AppTitle { get; set; } = "Ekip";

    public AiEndpointOptions Chat { get; set; } = new()
    {
        Model = "qwen/qwen3-30b-a3b",
        MaxOutputTokens = 600,
        Temperature = 0.4,
        TimeoutSeconds = 25
    };

    public AiEndpointOptions Memory { get; set; } = new()
    {
        Model = "google/gemini-2.5-flash-lite",
        MaxOutputTokens = 400,
        Temperature = 0.2,
        TimeoutSeconds = 25
    };

    public AiEmbeddingOptions Embedding { get; set; } = new();

    public string ResolveBaseUrl(string? overrideUrl) =>
        (string.IsNullOrWhiteSpace(overrideUrl) ? BaseUrl : overrideUrl).Trim().TrimEnd('/');

    public string ResolveApiKey(string? overrideKey) =>
        string.IsNullOrWhiteSpace(overrideKey) ? ApiKey.Trim() : overrideKey.Trim();
}

public sealed class AiEndpointOptions
{
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string Model { get; set; } = string.Empty;
    public string FallbackModel { get; set; } = string.Empty;
    public int MaxOutputTokens { get; set; } = 600;
    public double Temperature { get; set; } = 0.4;
    public string ReasoningEffort { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 25;
}

public sealed class AiEmbeddingOptions
{
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "openai/text-embedding-3-small";
    public int Dimensions { get; set; } = EkipSemanticVector.VectorDimensions;
    public bool NormalizeL2 { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 15;
}