using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Messaging;

internal sealed class MessagingRepository(EkipDbContext dbContext) : IMessagingRepository
{

    public void AddConversation(Conversation conversation)
    {
        dbContext.Set<Conversation>().Add(conversation);
    }

    public Task<Conversation?> GetConversationByIdAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Conversation>()
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
    }

    public async Task<Conversation?> GetConversationForUpdateAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM conversation WHERE id = {conversationId} AND is_deleted = false FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<Conversation>()
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
    }

    public Task<Conversation?> GetDirectConversationAsync(Guid userAId, Guid userBId, CancellationToken cancellationToken = default)
    {
        var (first, second) = userAId.CompareTo(userBId) < 0
            ? (userAId, userBId)
            : (userBId, userAId);

        return dbContext.Set<Conversation>()
            .FirstOrDefaultAsync(
                c => c.ParticipantOneId == first && c.ParticipantTwoId == second,
                cancellationToken);
    }

    public Task<Conversation?> GetGroupConversationByEkipIdAsync(Guid ekipId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Conversation>()
            .FirstOrDefaultAsync(c => c.EkipId == ekipId, cancellationToken);
    }

    public async Task<Conversation?> GetGroupConversationForUpdateByEkipIdAsync(Guid ekipId, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM conversation WHERE ekip_id = {ekipId} AND is_deleted = false FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<Conversation>()
            .FirstOrDefaultAsync(c => c.EkipId == ekipId, cancellationToken);
    }

    public Task<bool> ExistsDirectConversationAsync(Guid userAId, Guid userBId, CancellationToken cancellationToken = default)
    {
        var (first, second) = userAId.CompareTo(userBId) < 0
            ? (userAId, userBId)
            : (userBId, userAId);

        return dbContext.Set<Conversation>()
            .AnyAsync(
                c => c.ParticipantOneId == first && c.ParticipantTwoId == second,
                cancellationToken);
    }

    public Task<bool> ExistsGroupConversationAsync(Guid ekipId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Conversation>()
            .AnyAsync(c => c.EkipId == ekipId, cancellationToken);
    }


    public void AddParticipant(ConversationParticipant participant)
    {
        dbContext.Set<ConversationParticipant>().Add(participant);
    }

    public void AddParticipants(IEnumerable<ConversationParticipant> participants)
    {
        dbContext.Set<ConversationParticipant>().AddRange(participants);
    }

    public Task<ConversationParticipant?> GetParticipantAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ConversationParticipant>()
            .FirstOrDefaultAsync(p => p.ConversationId == conversationId && p.UserId == userId, cancellationToken);
    }

    public async Task<ConversationParticipant?> GetParticipantForUpdateAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM conversation_participant WHERE conversation_id = {conversationId} AND user_id = {userId} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<ConversationParticipant>()
            .FirstOrDefaultAsync(p => p.ConversationId == conversationId && p.UserId == userId, cancellationToken);
    }

    public Task<List<ConversationParticipant>> GetActiveParticipantsAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ConversationParticipant>()
            .Where(p => p.ConversationId == conversationId && p.IsActive)
            .ToListAsync(cancellationToken);
    }

    public Task<List<Guid>> GetActiveParticipantUserIdsAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ConversationParticipant>()
            .Where(p => p.ConversationId == conversationId && p.IsActive)
            .Select(p => p.UserId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> IsParticipantActiveAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ConversationParticipant>()
            .AnyAsync(p => p.ConversationId == conversationId && p.UserId == userId && p.IsActive, cancellationToken);
    }

    public Task IncrementUnreadCountForOtherParticipantsAsync(
        Guid conversationId,
        Guid senderId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ConversationParticipant>()
            .Where(p => p.ConversationId == conversationId && p.UserId != senderId && p.IsActive)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.UnreadCount, p => p.UnreadCount + 1)
                .SetProperty(p => p.UpdatedAtUtc, utcNow),
                cancellationToken);
    }


    public void AddMessage(ChatMessage message)
    {
        dbContext.Set<ChatMessage>().Add(message);
    }

    public Task<ChatMessage?> GetMessageByIdAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ChatMessage>()
            .FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);
    }

    public Task<Guid?> GetMessageIdByIdempotencyKeyAsync(Guid senderId, Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ChatMessage>()
            .AsNoTracking()
            .Where(m => m.SenderId == senderId && m.IdempotencyKey == idempotencyKey)
            .Select(m => (Guid?)m.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountUnreadMessagesAfterAsync(
            Guid conversationId,
            Guid userId,
            Guid lastReadMessageId,
            CancellationToken cancellationToken = default)
    {
        var systemEventType = (int)ChatMessageType.SystemEvent;

        return dbContext.Database
            .SqlQuery<int>($"SELECT COUNT(*)::int AS \"Value\" FROM chat_message WHERE conversation_id = {conversationId} AND id > {lastReadMessageId} AND sender_id <> {userId} AND type <> {systemEventType} AND is_deleted = false")
            .SingleAsync(cancellationToken);
    }
}