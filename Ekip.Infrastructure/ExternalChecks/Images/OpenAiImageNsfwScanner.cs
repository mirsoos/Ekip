using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.ExternalChecks.Images;

public sealed class OpenAiImageNsfwScanner : IImageNsfwScanner, IDisposable
{
    private static readonly string[] MonitoredCategories =
    [
        "sexual",
        "sexual/minors",
        "violence",
        "violence/graphic",
        "self-harm",
        "self-harm/intent",
        "self-harm/instructions"
    ];

    private readonly NsfwModerationOptions _options;
    private readonly ILogger<OpenAiImageNsfwScanner> _logger;
    private readonly HttpClient _httpClient;

    public NsfwThresholds Thresholds { get; }

    public OpenAiImageNsfwScanner(
        NsfwModerationOptions options,
        ILogger<OpenAiImageNsfwScanner> logger)
    {
        _options = options;
        _logger = logger;
        Thresholds = new NsfwThresholds(options.ApproveThreshold, options.RejectThreshold);

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        _httpClient = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
        };

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", options.OpenAiApiKey);
    }

    public async Task<NsfwScanResult> ScanImageByUrlAsync(
        string presignedImageUrl,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                model = _options.OpenAiModel,
                input = new object[]
                {
                    new
                    {
                        type = "image_url",
                        image_url = new { url = presignedImageUrl }
                    }
                }
            };

            using var response = await _httpClient.PostAsJsonAsync(
                _options.OpenAiEndpoint,
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var statusCode = (int)response.StatusCode;
                _logger.LogWarning(
                    "OpenAI moderation request failed with HTTP {StatusCode} for storage key '{StorageKey}'.",
                    statusCode,
                    storageKey);

                return new NsfwScanResult(
                    IsSuccess: false,
                    NsfwProbability: null,
                    ErrorMessage: $"OpenAI moderation API returned HTTP {statusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!document.RootElement.TryGetProperty("results", out var resultsElement) ||
                resultsElement.ValueKind != JsonValueKind.Array ||
                resultsElement.GetArrayLength() == 0)
            {
                return new NsfwScanResult(
                    IsSuccess: false,
                    NsfwProbability: null,
                    ErrorMessage: "OpenAI moderation API returned an empty results array.");
            }

            var firstResult = resultsElement[0];
            if (!firstResult.TryGetProperty("category_scores", out var scoresElement) ||
                scoresElement.ValueKind != JsonValueKind.Object)
            {
                return new NsfwScanResult(
                    IsSuccess: false,
                    NsfwProbability: null,
                    ErrorMessage: "OpenAI moderation API response is missing category_scores.");
            }

            var maxScore = 0m;
            foreach (var category in MonitoredCategories)
            {
                if (scoresElement.TryGetProperty(category, out var scoreProp) &&
                    scoreProp.TryGetDecimal(out var score) &&
                    score > maxScore)
                {
                    maxScore = score;
                }
            }

            var clamped = Math.Clamp(maxScore, 0m, 1m);
            return new NsfwScanResult(
                IsSuccess: true,
                NsfwProbability: decimal.Round(clamped, 4, MidpointRounding.AwayFromZero),
                ErrorMessage: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "OpenAI image moderation call threw an exception for storage key '{StorageKey}'.",
                storageKey);

            return new NsfwScanResult(
                IsSuccess: false,
                NsfwProbability: null,
                ErrorMessage: $"OpenAI moderation call failed: {ex.GetType().Name}.");
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}