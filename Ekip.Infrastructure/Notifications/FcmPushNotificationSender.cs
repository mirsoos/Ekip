using Ekip.Application.DTOs.Realtime;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Notification;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.Notifications;

internal sealed class FcmPushNotificationSender : IPushNotificationSender
{
    private readonly FirebaseMessaging _messaging;
    private readonly ILogger<FcmPushNotificationSender> _logger;

    public FcmPushNotificationSender(
        IOptions<PushNotificationOptions> optionsAccessor,
        ILogger<FcmPushNotificationSender> logger)
    {
        _logger = logger;
        var options = optionsAccessor.Value;

        var app = FirebaseApp.DefaultInstance ?? FirebaseApp.Create(new AppOptions
        {
            Credential = GoogleCredential.FromFile(options.FirebaseServiceAccountPath)
        });

        _messaging = FirebaseMessaging.GetMessaging(app);
    }

    public async Task<PushSendResultDto> SendAsync(
        PushMessagePayload payload,
        CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, string>
        {
            ["type"] = ((int)payload.Type).ToString(),
            ["type_name"] = payload.Type.ToString()
        };

        if (payload.ReferenceEntityId.HasValue)
            data["reference_entity_id"] = payload.ReferenceEntityId.Value.ToString("D");

        if (!string.IsNullOrWhiteSpace(payload.DeepLink))
            data["deep_link"] = payload.DeepLink;

        var message = new Message
        {
            Token = payload.DeviceToken,
            Notification = new FirebaseAdmin.Messaging.Notification
            {
                Title = payload.Title,
                Body = payload.Body
            },
            Data = data
        };

        try
        {
            await _messaging.SendAsync(message, cancellationToken);
            return new PushSendResultDto(true, false, null);
        }
        catch (FirebaseMessagingException ex) when (ex.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument)
        {
            return new PushSendResultDto(false, true, ex.MessagingErrorCode.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "FCM push delivery failed for type '{Type}'.", payload.Type);
            return new PushSendResultDto(false, false, ex.GetType().Name);
        }
    }
}