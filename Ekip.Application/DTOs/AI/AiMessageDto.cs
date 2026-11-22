namespace Ekip.Application.DTOs.AI;

public sealed record AiMessageDto(
    Guid Id,
    Guid ConversationId,
    bool SentByUser,
    string Content,
    int TokensUsed,
    IReadOnlyList<Guid> SuggestedEkipIds,
    DateTime CreatedAtUtc);