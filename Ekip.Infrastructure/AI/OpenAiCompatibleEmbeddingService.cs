using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.AI;

internal sealed class OpenAiCompatibleEmbeddingService : IEmbeddingService, IDisposable
{
    private const int MaxInputCharacters = 6000;

    private readonly AiEmbeddingOptions _embeddingOptions;
    private readonly string _endpointUrl;
    private readonly ILogger<OpenAiCompatibleEmbeddingService> _logger;
    private readonly HttpClient _httpClient;

    public string ActiveModel => _embeddingOptions.Model;

    public OpenAiCompatibleEmbeddingService(
        IOptions<AiOptions> optionsAccessor,
        ILogger<OpenAiCompatibleEmbeddingService> logger)
    {
        var rootOptions = optionsAccessor.Value;
        _embeddingOptions = rootOptions.Embedding;
        _logger = logger;
        _endpointUrl = $"{rootOptions.ResolveBaseUrl(_embeddingOptions.BaseUrl)}/embeddings";

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        _httpClient = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(_embeddingOptions.TimeoutSeconds)
        };

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", rootOptions.ResolveApiKey(_embeddingOptions.ApiKey));

        if (!string.IsNullOrWhiteSpace(rootOptions.AppReferer))
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("HTTP-Referer", rootOptions.AppReferer);

        if (!string.IsNullOrWhiteSpace(rootOptions.AppTitle))
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("X-Title", rootOptions.AppTitle);
    }

    public async Task<Result<EmbeddingResultDto>> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return AiErrors.InvalidMessageContent;

        var trimmed = text.Trim();
        var safeInput = trimmed.Length <= MaxInputCharacters
            ? trimmed
            : trimmed[..MaxInputCharacters];

        try
        {
            var payload = new
            {
                model = _embeddingOptions.Model,
                input = safeInput,
                dimensions = _embeddingOptions.Dimensions,
                encoding_format = "float"
            };

            using var response = await _httpClient.PostAsJsonAsync(
                _endpointUrl,
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Embedding request failed with HTTP {StatusCode} for model '{Model}'.",
                    (int)response.StatusCode,
                    _embeddingOptions.Model);

                return AiErrors.ProviderUnavailable;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!TryExtractVector(document.RootElement, out var vector, out var modelUsed, out var promptTokens))
            {
                _logger.LogWarning(
                    "Embedding response payload was invalid or did not match expected dimensions ({Dimensions}) for model '{Model}'.",
                    _embeddingOptions.Dimensions,
                    _embeddingOptions.Model);

                return AiErrors.ProviderUnavailable;
            }

            return new EmbeddingResultDto(vector, modelUsed, promptTokens);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Embedding provider call failed for model '{Model}' ({ExceptionType}).",
                _embeddingOptions.Model,
                ex.GetType().Name);

            return AiErrors.ProviderUnavailable;
        }
    }

    private bool TryExtractVector(
        JsonElement root,
        out float[] vector,
        out string modelUsed,
        out int promptTokens)
    {
        vector = [];
        modelUsed = _embeddingOptions.Model;
        promptTokens = 0;

        if (!root.TryGetProperty("data", out var dataElement) ||
            dataElement.ValueKind != JsonValueKind.Array ||
            dataElement.GetArrayLength() == 0)
        {
            return false;
        }

        var firstItem = dataElement[0];
        if (!firstItem.TryGetProperty("embedding", out var embeddingElement) ||
            embeddingElement.ValueKind != JsonValueKind.Array ||
            embeddingElement.GetArrayLength() != _embeddingOptions.Dimensions)
        {
            return false;
        }

        var buffer = new float[_embeddingOptions.Dimensions];
        double sumSquares = 0;
        var index = 0;

        foreach (var item in embeddingElement.EnumerateArray())
        {
            if (!item.TryGetSingle(out var value) || !float.IsFinite(value))
                return false;

            buffer[index++] = value;
            sumSquares += (double)value * value;
        }

        var norm = Math.Sqrt(sumSquares);
        if (norm <= 0d || !double.IsFinite(norm))
            return false;

        if (_embeddingOptions.NormalizeL2)
        {
            var invNorm = (float)(1d / norm);
            for (var i = 0; i < buffer.Length; i++)
                buffer[i] *= invNorm;
        }

        if (root.TryGetProperty("model", out var modelElement) && modelElement.ValueKind == JsonValueKind.String)
            modelUsed = modelElement.GetString() ?? _embeddingOptions.Model;

        if (root.TryGetProperty("usage", out var usageElement) &&
            usageElement.ValueKind == JsonValueKind.Object &&
            usageElement.TryGetProperty("prompt_tokens", out var tokensElement) &&
            tokensElement.TryGetInt32(out var parsedTokens) &&
            parsedTokens >= 0)
        {
            promptTokens = parsedTokens;
        }

        vector = buffer;
        return true;
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}