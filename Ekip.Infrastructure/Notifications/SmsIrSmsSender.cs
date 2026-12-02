using System.Net.Http.Json;
using System.Text.Json;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Notifications;

internal sealed class SmsIrSmsSender : ISmsSender, IDisposable
{
    private readonly NotificationDeliveryOptions _options;
    private readonly ILogger<SmsIrSmsSender> _logger;
    private readonly HttpClient _httpClient;

    public SmsIrSmsSender(
        NotificationDeliveryOptions options,
        ILogger<SmsIrSmsSender> logger)
    {
        _options = options;
        _logger = logger;

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        _httpClient = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(options.SmsIrTimeoutSeconds)
        };

        _httpClient.DefaultRequestHeaders.Add("X-API-KEY", options.SmsIrApiKey);
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
    }

    public async Task<Result> SendOtpAsync(
        string phoneNumber,
        string code,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        if (!_options.SmsIrTemplateIds.TryGetValue(purpose, out var templateId))
        {
            _logger.LogError("SMS.ir templateId is not configured for OtpPurpose '{Purpose}'.", purpose);
            return AuthErrors.OtpDeliveryFailed;
        }

        try
        {
            var payload = new
            {
                mobile = phoneNumber.Trim().TrimStart('+'),
                templateId,
                parameters = new[]
                {
                    new
                    {
                        name = _options.SmsIrParameterName,
                        value = code
                    }
                }
            };

            using var response = await _httpClient.PostAsJsonAsync(
                _options.SmsIrVerifyEndpoint,
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "SMS.ir verify request failed with HTTP {StatusCode} for purpose '{Purpose}'.",
                    (int)response.StatusCode,
                    purpose);
                return AuthErrors.OtpDeliveryFailed;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (doc.RootElement.TryGetProperty("status", out var statusProp) &&
                statusProp.TryGetInt32(out var status) &&
                status == 1)
            {
                return Result.Success();
            }

            _logger.LogWarning(
                "SMS.ir verify API returned non-success status for purpose '{Purpose}'.",
                purpose);
            return AuthErrors.OtpDeliveryFailed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SMS.ir verify API call threw an exception for purpose '{Purpose}'.", purpose);
            return AuthErrors.OtpDeliveryFailed;
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}