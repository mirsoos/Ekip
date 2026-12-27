using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;

namespace Ekip.Application.Interfaces.Queries.Messaging;

public interface IMessagingQueries
{
    Task<CursorPagedResult<ConversationListItemDto>> GetConversationsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<ChatMessageItemDto?>> GetMessagesAsync(
        Guid conversationId,
        Guid viewerUserId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(bool Exists, bool IsActiveParticipant, ConversationListItemDto? Conversation)> GetEkipConversationAsync(
        Guid ekipId,
        Guid viewerUserId,
        CancellationToken cancellationToken = default);
}