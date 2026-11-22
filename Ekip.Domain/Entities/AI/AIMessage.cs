using Ekip.Domain.Base;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.AI;

public class AIMessage : BaseEntity, IAggregateRoot, ICreatedAuditable
{
    public const int MaxContentLength = 8000;
    public const int MaxSuggestedEkips = 20;

    private readonly List<Guid> _suggestedEkipIds = [];

    public string Content { get; private set; }
    public bool SentByUser { get; private set; }
    public Guid AIConversationId { get; private set; }
    public int TokensUsed { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public IReadOnlyCollection<Guid> SuggestedEkipIds => _suggestedEkipIds.AsReadOnly();

    private AIMessage()
    {
        Content = null!;
    }

    private AIMessage(
        Guid aiConversationId,
        Guid idempotencyKey,
        string content,
        bool sentByUser,
        int tokensUsed,
        List<Guid>? suggestedEkipIds)
    {
        AIConversationId = aiConversationId;
        IdempotencyKey = idempotencyKey;
        Content = content;
        SentByUser = sentByUser;
        TokensUsed = tokensUsed;

        if (suggestedEkipIds is { Count: > 0 })
            _suggestedEkipIds.AddRange(suggestedEkipIds);
    }

    public static Result<AIMessage> CreateUserMessage(
        Guid aiConversationId,
        Guid idempotencyKey,
        string content)
    {
        if (aiConversationId == Guid.Empty)
            throw new ArgumentException("AIConversationId cannot be empty.", nameof(aiConversationId));

        if (idempotencyKey == Guid.Empty)
            throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));

        if (string.IsNullOrWhiteSpace(content))
            return AiErrors.InvalidMessageContent;

        var trimmed = content.Trim();
        if (trimmed.Length > MaxContentLength)
            return AiErrors.InvalidMessageContent;

        return new AIMessage(
            aiConversationId,
            idempotencyKey,
            trimmed,
            sentByUser: true,
            tokensUsed: 0,
            suggestedEkipIds: null);
    }

    public static Result<AIMessage> CreateAssistantMessage(
        Guid aiConversationId,
        Guid idempotencyKey,
        string content,
        int tokensUsed,
        IEnumerable<Guid>? suggestedEkipIds = null)
    {
        if (aiConversationId == Guid.Empty)
            throw new ArgumentException("AIConversationId cannot be empty.", nameof(aiConversationId));

        if (idempotencyKey == Guid.Empty)
            throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));

        if (string.IsNullOrWhiteSpace(content))
            return AiErrors.InvalidMessageContent;

        var trimmed = content.Trim();
        if (trimmed.Length > MaxContentLength)
            return AiErrors.InvalidMessageContent;

        if (tokensUsed < 0)
            return AiErrors.InvalidTokensUsed;

        List<Guid>? deduplicated = null;
        if (suggestedEkipIds is not null)
        {
            var seen = new HashSet<Guid>();
            deduplicated = [];

            foreach (var ekipId in suggestedEkipIds)
            {
                if (ekipId == Guid.Empty)
                    return AiErrors.InvalidSuggestedEkips;

                if (seen.Add(ekipId))
                {
                    if (deduplicated.Count >= MaxSuggestedEkips)
                        return AiErrors.InvalidSuggestedEkips;

                    deduplicated.Add(ekipId);
                }
            }
        }

        return new AIMessage(
            aiConversationId,
            idempotencyKey,
            trimmed,
            sentByUser: false,
            tokensUsed: tokensUsed,
            suggestedEkipIds: deduplicated);
    }
}