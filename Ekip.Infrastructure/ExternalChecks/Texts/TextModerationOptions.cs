namespace Ekip.Infrastructure.ExternalChecks.Text;

public enum TextModerationProviderMode
{
    Deterministic = 1,
    OpenAiModerations = 2,
    OpenAiCompatibleGuard = 3
}

public sealed class TextModerationOptions
{
    public const string SectionName = "TextModeration";

    public TextModerationProviderMode Provider { get; set; } = TextModerationProviderMode.Deterministic;
    public decimal ApproveThreshold { get; set; } = 0.20m;
    public decimal RejectThreshold { get; set; } = 0.80m;
    public string Endpoint { get; set; } = "https://api.openai.com/v1/moderations";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "omni-moderation-latest";
    public int TimeoutSeconds { get; set; } = 15;
}