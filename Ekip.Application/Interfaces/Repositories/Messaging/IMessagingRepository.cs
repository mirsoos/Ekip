using Ekip.Domain.Entities.Messaging;

namespace Ekip.Application.Interfaces.Repositories.Messaging;

public interface IMessagingRepository
{
    void AddConversation(Conversation conversation);
    Task<Conversation?> GetConversationByIdAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task<Conversation?> GetConversationForUpdateAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task<Conversation?> GetDirectConversationAsync(Guid userAId, Guid userBId, CancellationToken cancellationToken = default);
    Task<Conversation?> GetGroupConversationByEkipIdAsync(Guid ekipId, CancellationToken cancellationToken = default);
    Task<Conversation?> GetGroupConversationForUpdateByEkipIdAsync(Guid ekipId, CancellationToken cancellationToken = default);
    Task<bool> ExistsDirectConversationAsync(Guid userAId, Guid userBId, CancellationToken cancellationToken = default);
    Task<bool> ExistsGroupConversationAsync(Guid ekipId, CancellationToken cancellationToken = default);

    void AddParticipant(ConversationParticipant participant);
    void AddParticipants(IEnumerable<ConversationParticipant> participants);
    Task<ConversationParticipant?> GetParticipantAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default);
    Task<ConversationParticipant?> GetParticipantForUpdateAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default);
    Task<List<ConversationParticipant>> GetActiveParticipantsAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task<List<Guid>> GetActiveParticipantUserIdsAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task<bool> IsParticipantActiveAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default);
    Task IncrementUnreadCountForOtherParticipantsAsync(Guid conversationId, Guid senderId, DateTime utcNow, CancellationToken cancellationToken = default);

    void AddMessage(ChatMessage message);
    Task<ChatMessage?> GetMessageByIdAsync(Guid messageId, CancellationToken cancellationToken = default);
    Task<Guid?> GetMessageIdByIdempotencyKeyAsync(Guid senderId, Guid idempotencyKey, CancellationToken cancellationToken = default);
    Task<int> CountUnreadMessagesAfterAsync(Guid conversationId, Guid userId, Guid lastReadMessageId, CancellationToken cancellationToken = default);
}