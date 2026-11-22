using Ekip.Domain.Entities.AI;

namespace Ekip.Application.Interfaces.Repositories.AI;

public interface IAiConversationRepository
{
    Task<AIConversation?> GetByIdAsync(Guid conversationId, CancellationToken cancellationToken = default);

    Task<AIConversation?> GetForUpdateAsync(Guid conversationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AIMessage>> GetTurnByIdempotencyKeyAsync(
        Guid conversationId,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AIMessage>> GetRecentMessagesAsync(
        Guid conversationId,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AIMessage>> GetUnextractedMessagesAsync(
        Guid conversationId,
        DateTime? afterUtc,
        int maxTake,
        CancellationToken cancellationToken = default);

    void AddConversation(AIConversation conversation);

    void AddMessage(AIMessage message);
}