using Ekip.Application.DTOs.Realtime;
using Ekip.Application.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Ekip.Api.Realtime;

internal sealed class SignalRRealtimeNotifier(IHubContext<EkipHub> hubContext) : IRealtimeNotifier
{
    public const string NotificationReceivedEvent = "notification_received";
    public const string ChatMessageReceivedEvent = "chat_message_received";

    public Task NotifyNotificationAsync(
        Guid recipientUserId,
        RealtimeNotificationPayload payload,
        CancellationToken cancellationToken = default)
    {
        return hubContext.Clients
            .Group(EkipHub.UserGroup(recipientUserId))
            .SendAsync(NotificationReceivedEvent, payload, cancellationToken);
    }

    public Task NotifyNewChatMessageAsync(
        RealtimeChatMessagePayload payload,
        IReadOnlyCollection<Guid> participantUserIds,
        CancellationToken cancellationToken = default)
    {
        if (participantUserIds.Count == 0)
            return Task.CompletedTask;

        var groups = participantUserIds
            .Distinct()
            .Select(EkipHub.UserGroup)
            .ToList();

        return hubContext.Clients
            .Groups(groups)
            .SendAsync(ChatMessageReceivedEvent, payload, cancellationToken);
    }
}