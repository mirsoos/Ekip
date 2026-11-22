using Ekip.Domain.Base;
using Ekip.Domain.Enums.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Events.AI;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.AI;

public class AIConversation : BaseEntity, IAggregateRoot, IAuditableEntity, ISoftDeletable
{
    public const int MaxTitleLength = 200;

    public Guid UserId { get; private set; }
    public string? Title { get; private set; }
    public AIContextMode ContextMode { get; private set; }
    public int TotalTokensUsed { get; private set; }
    public bool IsMemoryExtracted { get; private set; }
    public DateTime? LastMemoryExtractedAtUtc { get; private set; }
    public DateTime LastActivityAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private AIConversation() { }

    private AIConversation(
        Guid userId,
        AIContextMode contextMode,
        string? title,
        DateTime utcNow)
    {
        UserId = userId;
        ContextMode = contextMode;
        Title = title;
        TotalTokensUsed = 0;
        IsMemoryExtracted = false;
        LastActivityAtUtc = utcNow;
        IsDeleted = false;
    }

    public static Result<AIConversation> Start(
        Guid userId,
        AIContextMode contextMode,
        DateTime utcNow,
        string? title = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (!Enum.IsDefined(contextMode))
            return AiErrors.InvalidContextMode;

        string? normalizedTitle = null;
        if (title is not null)
        {
            var trimmed = title.Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxTitleLength)
                return AiErrors.InvalidConversationTitle;

            normalizedTitle = trimmed;
        }

        return new AIConversation(userId, contextMode, normalizedTitle, utcNow);
    }

    public Result Rename(string title)
    {
        if (IsDeleted)
            return AiErrors.ConversationDeleted;

        if (string.IsNullOrWhiteSpace(title))
            return AiErrors.InvalidConversationTitle;

        var trimmed = title.Trim();
        if (trimmed.Length > MaxTitleLength)
            return AiErrors.InvalidConversationTitle;

        Title = trimmed;
        return Result.Success();
    }

    public Result RecordMessageExchange(
        Guid userMessageId,
        Guid assistantMessageId,
        int tokensUsed,
        DateTime utcNow,
        string? autoTitle = null)
    {
        if (userMessageId == Guid.Empty)
            throw new ArgumentException("UserMessageId cannot be empty.", nameof(userMessageId));

        if (assistantMessageId == Guid.Empty)
            throw new ArgumentException("AssistantMessageId cannot be empty.", nameof(assistantMessageId));

        if (IsDeleted)
            return AiErrors.ConversationDeleted;

        if (tokensUsed < 0 || tokensUsed > int.MaxValue - TotalTokensUsed)
            return AiErrors.InvalidTokensUsed;

        TotalTokensUsed += tokensUsed;
        LastActivityAtUtc = utcNow;
        IsMemoryExtracted = false;

        if (Title is null && !string.IsNullOrWhiteSpace(autoTitle))
        {
            var trimmed = autoTitle.Trim();
            Title = trimmed.Length <= MaxTitleLength
                ? trimmed
                : trimmed[..MaxTitleLength];
        }

        AddDomainEvent(new AiMessageExchangedDomainEvent(
            Id,
            UserId,
            userMessageId,
            assistantMessageId,
            tokensUsed,
            utcNow));

        return Result.Success();
    }

    public Result MarkMemoryExtracted(DateTime extractedAtUtc)
    {
        if (IsDeleted)
            return AiErrors.ConversationDeleted;

        IsMemoryExtracted = true;
        LastMemoryExtractedAtUtc = extractedAtUtc;
        return Result.Success();
    }

    public Result SoftDelete(DateTime utcNow)
    {
        if (IsDeleted)
            return AiErrors.ConversationDeleted;

        IsDeleted = true;
        DeletedAtUtc = utcNow;

        AddDomainEvent(new AiConversationDeletedDomainEvent(Id, UserId, utcNow));
        return Result.Success();
    }
}