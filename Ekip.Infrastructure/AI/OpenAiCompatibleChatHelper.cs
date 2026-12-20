using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.AI;

internal sealed record ChatCompletionMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record ChatCompletionResult(
    string Content,
    string ModelUsed,
    int TotalTokens);

internal static class OpenAiCompatibleChatHelper
{
    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static HttpClient CreateHttpClient(
        string apiKey,
        string appReferer,
        string appTitle,
        int timeoutSeconds)
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        var client = new HttpClient(handler, disposeHandler: true)
        {
            // Individual calls enforce a stricter global budget via linked CancellationTokenSource.
            Timeout = TimeSpan.FromSeconds(Math.Max(timeoutSeconds + 5, 10))
        };

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        if (!string.IsNullOrWhiteSpace(appReferer))
            client.DefaultRequestHeaders.TryAddWithoutValidation("HTTP-Referer", appReferer);

        if (!string.IsNullOrWhiteSpace(appTitle))
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-Title", appTitle);

        return client;
    }

    public static async Task<Result<ChatCompletionResult>> SendWithFallbackAsync(
        HttpClient httpClient,
        string endpointUrl,
        AiEndpointOptions endpointOptions,
        IReadOnlyList<ChatCompletionMessage> messages,
        object responseFormat,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var hasFallback = !string.IsNullOrWhiteSpace(endpointOptions.FallbackModel) &&
                          !string.Equals(
                              endpointOptions.FallbackModel.Trim(),
                              endpointOptions.Model.Trim(),
                              StringComparison.OrdinalIgnoreCase);

        var totalBudget = TimeSpan.FromSeconds(endpointOptions.TimeoutSeconds);
        using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budgetCts.CancelAfter(totalBudget);

        var primaryTimeout = hasFallback
            ? TimeSpan.FromMilliseconds(totalBudget.TotalMilliseconds * 0.65)
            : totalBudget;

        var primaryAttempt = await TrySendSingleAsync(
            httpClient,
            endpointUrl,
            endpointOptions.Model,
            endpointOptions,
            messages,
            responseFormat,
            primaryTimeout,
            budgetCts.Token,
            cancellationToken,
            logger);

        if (primaryAttempt.Result.IsSuccess)
            return primaryAttempt.Result;

        if (!hasFallback || !primaryAttempt.AllowFallback || budgetCts.IsCancellationRequested)
            return primaryAttempt.Result;

        logger.LogWarning(
            "Primary AI model '{PrimaryModel}' failed; falling back to '{FallbackModel}'.",
            endpointOptions.Model,
            endpointOptions.FallbackModel);

        var fallbackAttempt = await TrySendSingleAsync(
            httpClient,
            endpointUrl,
            endpointOptions.FallbackModel.Trim(),
            endpointOptions,
            messages,
            responseFormat,
            totalBudget,
            budgetCts.Token,
            cancellationToken,
            logger);

        return fallbackAttempt.Result;
    }

    private static async Task<(Result<ChatCompletionResult> Result, bool AllowFallback)> TrySendSingleAsync(
        HttpClient httpClient,
        string endpointUrl,
        string model,
        AiEndpointOptions options,
        IReadOnlyList<ChatCompletionMessage> messages,
        object responseFormat,
        TimeSpan attemptTimeout,
        CancellationToken budgetToken,
        CancellationToken callerToken,
        ILogger logger)
    {
        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(budgetToken);
        attemptCts.CancelAfter(attemptTimeout);

        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = messages,
            ["temperature"] = options.Temperature,
            ["max_tokens"] = options.MaxOutputTokens,
            ["response_format"] = responseFormat
        };

        if (!string.IsNullOrWhiteSpace(options.ReasoningEffort))
            payload["reasoning"] = new Dictionary<string, string> { ["effort"] = options.ReasoningEffort };

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                endpointUrl,
                payload,
                RequestJsonOptions,
                attemptCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var status = response.StatusCode;
                logger.LogWarning(
                    "AI chat completion failed with HTTP {StatusCode} for model '{Model}'.",
                    (int)status,
                    model);

                var allowFallback = status is
                    HttpStatusCode.TooManyRequests or
                    HttpStatusCode.InternalServerError or
                    HttpStatusCode.BadGateway or
                    HttpStatusCode.ServiceUnavailable or
                    HttpStatusCode.GatewayTimeout;

                return (AiErrors.ProviderUnavailable, allowFallback);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(attemptCts.Token);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: attemptCts.Token);

            if (!TryExtractCompletion(document.RootElement, model, out var completion))
            {
                logger.LogWarning(
                    "AI chat completion returned an empty or malformed payload for model '{Model}'.",
                    model);

                return (AiErrors.ProviderUnavailable, true);
            }

            return (completion, false);
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "AI chat completion call failed for model '{Model}' ({ExceptionType}).",
                model,
                ex.GetType().Name);

            return (AiErrors.ProviderUnavailable, true);
        }
    }

    private static bool TryExtractCompletion(
        JsonElement root,
        string fallbackModel,
        out ChatCompletionResult completion)
    {
        completion = null!;

        if (!root.TryGetProperty("choices", out var choicesElement) ||
            choicesElement.ValueKind != JsonValueKind.Array ||
            choicesElement.GetArrayLength() == 0)
        {
            return false;
        }

        var firstChoice = choicesElement[0];
        if (!firstChoice.TryGetProperty("message", out var messageElement) ||
            !messageElement.TryGetProperty("content", out var contentElement) ||
            contentElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var content = contentElement.GetString();
        if (string.IsNullOrWhiteSpace(content))
            return false;

        var modelUsed = fallbackModel;
        if (root.TryGetProperty("model", out var modelElement) && modelElement.ValueKind == JsonValueKind.String)
            modelUsed = modelElement.GetString() ?? fallbackModel;

        var totalTokens = 0;
        if (root.TryGetProperty("usage", out var usageElement) && usageElement.ValueKind == JsonValueKind.Object)
        {
            if (usageElement.TryGetProperty("total_tokens", out var totalElement) &&
                totalElement.TryGetInt32(out var parsedTotal) &&
                parsedTotal >= 0)
            {
                totalTokens = parsedTotal;
            }
            else
            {
                var prompt = usageElement.TryGetProperty("prompt_tokens", out var pEl) && pEl.TryGetInt32(out var pVal)
                    ? Math.Max(0, pVal)
                    : 0;
                var output = usageElement.TryGetProperty("completion_tokens", out var cEl) && cEl.TryGetInt32(out var cVal)
                    ? Math.Max(0, cVal)
                    : 0;
                totalTokens = prompt + output;
            }
        }

        completion = new ChatCompletionResult(content, modelUsed, totalTokens);
        return true;
    }

    public static string ExtractJsonObject(string rawContent)
    {
        var trimmed = rawContent.Trim();

        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            if (firstNewLine >= 0)
                trimmed = trimmed[(firstNewLine + 1)..];

            if (trimmed.EndsWith("```", StringComparison.Ordinal))
                trimmed = trimmed[..^3];

            trimmed = trimmed.Trim();
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');

        if (start >= 0 && end > start)
            return trimmed[start..(end + 1)];

        return trimmed;
    }

    public static string FormatLocalTime(DateTime utcDateTime, string? timeZoneId)
    {
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
                var local = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
                return $"{local:yyyy-MM-dd HH:mm} ({tz.Id})";
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return $"{utc:yyyy-MM-dd HH:mm} (UTC)";
    }
}