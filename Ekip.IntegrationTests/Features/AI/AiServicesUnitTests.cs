using Ekip.Domain.Entities.AI;
using Ekip.Infrastructure.AI;
using Ekip.Infrastructure.ExternalChecks.Text;
using Xunit;

namespace Ekip.IntegrationTests.Features.AI;

public sealed class AiServicesUnitTests
{
    [Fact]
    public void ExtractJsonObject_ShouldStripMarkdownCodeFences_AndSurroundingText()
    {
        var raw = """
            ```json
            {"reply_content":"Hello","suggested_ekip_ids":[],"suggested_title":"Test"}
            ```
            """;

        var extracted = OpenAiCompatibleChatHelper.ExtractJsonObject(raw);
        Assert.StartsWith("{", extracted);
        Assert.EndsWith("}", extracted);
        Assert.DoesNotContain("```", extracted);

        var noisy = "Sure! Here is the JSON:\n{\"ok\":true}\nHope this helps.";
        Assert.Equal("{\"ok\":true}", OpenAiCompatibleChatHelper.ExtractJsonObject(noisy));
    }

    [Fact]
    public void FormatLocalTime_ShouldConvertUtcToTehran_AndFallbackSafelyOnUnknownZone()
    {
        var utc = new DateTime(2026, 5, 1, 15, 30, 0, DateTimeKind.Utc);

        var tehran = OpenAiCompatibleChatHelper.FormatLocalTime(utc, "Asia/Tehran");
        Assert.Equal("2026-05-01 19:00 (Asia/Tehran)", tehran);

        var fallback = OpenAiCompatibleChatHelper.FormatLocalTime(utc, "Invalid/Zone_Name");
        Assert.Equal("2026-05-01 15:30 (UTC)", fallback);
    }

    [Fact]
    public void NormalizeText_ShouldUnifyArabicChars_AndStripZeroWidthEvasionChars()
    {
        var evaded = "ك\u200Bا\u200Cف\u200Dه ي\uFEFFار";
        var normalized = OpenAiCompatibleTextModerationService.NormalizeText(evaded);

        Assert.Equal("کافه یار", normalized);
    }

    [Fact]
    public void HasExcessiveLinks_ShouldFlagSpamAboveThreshold()
    {
        var ok = "Visit https://a.com and http://b.com and https://c.com";
        Assert.False(OpenAiCompatibleTextModerationService.HasExcessiveLinks(ok));

        var spam = string.Join(' ', Enumerable.Range(1, 6).Select(i => $"https://spam{i}.example"));
        Assert.True(OpenAiCompatibleTextModerationService.HasExcessiveLinks(spam));
    }

    [Fact]
    public void AiOptionsValidator_ShouldRejectChatTimeoutAboveLockTtl_AndInvalidDimensions()
    {
        var validator = new AiOptionsValidator();
        var invalid = new AiOptions
        {
            Provider = AiProviderMode.OpenAiCompatible,
            BaseUrl = "https://openrouter.ai/api/v1",
            ApiKey = "test-key",
            Chat = new AiEndpointOptions
            {
                Model = "qwen/qwen3-30b-a3b",
                MaxOutputTokens = 600,
                Temperature = 0.4,
                TimeoutSeconds = 50
            },
            Memory = new AiEndpointOptions
            {
                Model = "google/gemini-2.5-flash-lite",
                MaxOutputTokens = 400,
                Temperature = 0.2,
                TimeoutSeconds = 25
            },
            Embedding = new AiEmbeddingOptions
            {
                Model = "openai/text-embedding-3-small",
                Dimensions = 768
            }
        };

        var result = validator.Validate(null, invalid);
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains("TimeoutSeconds"));
        Assert.Contains(result.Failures, f => f.Contains("Dimensions"));
    }

    [Fact]
    public void TextModerationOptionsValidator_ShouldRejectInvertedThresholds_AndMissingApiKey()
    {
        var validator = new TextModerationOptionsValidator();
        var invalid = new TextModerationOptions
        {
            Provider = TextModerationProviderMode.OpenAiCompatibleGuard,
            ApproveThreshold = 0.90m,
            RejectThreshold = 0.20m,
            Endpoint = "https://openrouter.ai/api/v1/chat/completions",
            ApiKey = "",
            Model = "google/gemini-2.5-flash-lite"
        };

        var result = validator.Validate(null, invalid);
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains("ApproveThreshold"));
        Assert.Contains(result.Failures, f => f.Contains("ApiKey"));
    }

    [Fact]
    public async Task DeterministicEmbeddingService_ShouldReturnNormalized1536UnitVector()
    {
        var service = new DeterministicEmbeddingService();
        var result = await service.GenerateEmbeddingAsync("Board game evening at a cozy cafe");

        Assert.True(result.IsSuccess);
        Assert.Equal(EkipSemanticVector.VectorDimensions, result.Value.Vector.Length);

        var norm = Math.Sqrt(result.Value.Vector.Sum(v => (double)v * v));
        Assert.InRange(norm, 0.999, 1.001);
    }
}