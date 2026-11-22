namespace Ekip.Application.DTOs.AI;

public sealed record SendAiMessageResultDto(
    Guid ConversationId,
    Guid UserMessageId,
    Guid AssistantMessageId,
    string ReplyContent,
    int TokensUsed,
    IReadOnlyList<Guid> SuggestedEkipIds,
    int RemainingDailyQuota,
    DateTime CreatedAtUtc);