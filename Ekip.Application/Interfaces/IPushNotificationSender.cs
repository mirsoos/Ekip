using Ekip.Application.DTOs.Realtime;

namespace Ekip.Application.Interfaces;

public interface IPushNotificationSender
{
    Task<PushSendResultDto> SendAsync(
        PushMessagePayload payload,
        CancellationToken cancellationToken = default);
}