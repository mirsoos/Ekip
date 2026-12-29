using Ekip.Application.DTOs.Realtime;

namespace Ekip.Application.Interfaces;

public interface IRealtimeNotifier
{
    Task NotifyNotificationAsync(
        Guid recipientUserId,
        RealtimeNotificationPayload payload,
        CancellationToken cancellationToken = default);

    Task NotifyNewChatMessageAsync(
        RealtimeChatMessagePayload payload,
        IReadOnlyCollection<Guid> participantUserIds,
        CancellationToken cancellationToken = default);
}