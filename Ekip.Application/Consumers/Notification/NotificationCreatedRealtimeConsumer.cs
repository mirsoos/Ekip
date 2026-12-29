using Ekip.Application.DTOs.Realtime;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Events.Notification;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Consumers.Notification;

public sealed class NotificationCreatedRealtimeConsumer(
    IRealtimeNotifier realtimeNotifier,
    IPresenceService presenceService,
    IUserDeviceSessionQueries sessionQueries,
    IUserDeviceSessionRepository sessionRepository,
    IPushNotificationSender pushSender,
    TimeProvider timeProvider,
    ILogger<NotificationCreatedRealtimeConsumer> logger) : IConsumer<NotificationCreatedDomainEvent>
{
    public async Task Consume(ConsumeContext<NotificationCreatedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var realtimePayload = new RealtimeNotificationPayload(
            msg.NotificationId,
            msg.Type,
            msg.Title,
            msg.Body,
            msg.ActorId,
            msg.ReferenceEntityId,
            msg.DeepLink,
            msg.OccurredOnUtc);

        try
        {
            await realtimeNotifier.NotifyNotificationAsync(msg.RecipientId, realtimePayload, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to push realtime notification '{NotificationId}' to user '{UserId}'.",
                msg.NotificationId,
                msg.RecipientId);
        }

        // Only send background push notifications when the user has no active SignalR connection
        bool isOnline;
        try
        {
            isOnline = await presenceService.IsOnlineAsync(msg.RecipientId, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to check online presence for user '{UserId}'.", msg.RecipientId);
            isOnline = false;
        }

        if (isOnline)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var tokens = await sessionQueries.GetActivePushTokensAsync(msg.RecipientId, utcNow, ct);
        foreach (var token in tokens)
        {
            try
            {
                var pushResult = await pushSender.SendAsync(
                    new PushMessagePayload(
                        token,
                        msg.Title,
                        msg.Body,
                        msg.Type,
                        msg.ReferenceEntityId,
                        msg.DeepLink),
                    ct);

                if (pushResult.IsTokenUnregistered)
                {
                    await sessionRepository.ClearPushTokenAsync(token, utcNow, ct);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Push notification dispatch failed for user '{UserId}'.", msg.RecipientId);
            }
        }
    }
}