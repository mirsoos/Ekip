using Ekip.Application.DTOs.Realtime;
using Ekip.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Notifications;

internal sealed class DeterministicPushNotificationSender(
    ILogger<DeterministicPushNotificationSender> logger) : IPushNotificationSender
{
    public Task<PushSendResultDto> SendAsync(
        PushMessagePayload payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (payload.DeviceToken.Contains("unregistered", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new PushSendResultDto(false, true, "Simulated unregistered device token."));

        logger.LogInformation(
            "Deterministic push notification recorded for type '{Type}'.",
            payload.Type);

        return Task.FromResult(new PushSendResultDto(true, false, null));
    }
}