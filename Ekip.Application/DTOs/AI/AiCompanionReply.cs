namespace Ekip.Application.DTOs.AI;

public sealed record AiCompanionReply(
    string Content,
    int TokensUsed,
    IReadOnlyList<Guid> SuggestedEkipIds,
    string? SuggestedConversationTitle = null);