using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.AI;

internal sealed class AiConversationRepository(EkipDbContext dbContext) : IAiConversationRepository
{
    public async Task<AIConversation?> GetByIdAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
        => await dbContext.AIConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

    public async Task<AIConversation?> GetForUpdateAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM ai_conversation WHERE id = {conversationId} AND is_deleted = FALSE FOR UPDATE",
            cancellationToken);

        return await dbContext.AIConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
    }

    public async Task<IReadOnlyList<AIMessage>> GetTurnByIdempotencyKeyAsync(
        Guid conversationId,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
        => await dbContext.AIMessages
            .AsNoTracking()
            .Where(m => m.AIConversationId == conversationId && m.IdempotencyKey == idempotencyKey)
            .OrderBy(m => m.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AIMessage>> GetRecentMessagesAsync(
        Guid conversationId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var newestFirst = await dbContext.AIMessages
            .AsNoTracking()
            .Where(m => m.AIConversationId == conversationId)
            .OrderByDescending(m => m.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        newestFirst.Reverse();
        return newestFirst;
    }

    public async Task<IReadOnlyList<AIMessage>> GetUnextractedMessagesAsync(
        Guid conversationId,
        DateTime? afterUtc,
        int maxTake,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.AIMessages
            .AsNoTracking()
            .Where(m => m.AIConversationId == conversationId);

        if (afterUtc.HasValue)
            query = query.Where(m => m.CreatedAtUtc > afterUtc.Value);

        return await query
            .OrderBy(m => m.Id)
            .Take(maxTake)
            .ToListAsync(cancellationToken);
    }

    public void AddConversation(AIConversation conversation) => dbContext.AIConversations.Add(conversation);

    public void AddMessage(AIMessage message) => dbContext.AIMessages.Add(message);
}