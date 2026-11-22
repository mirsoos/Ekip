using Ekip.Domain.Enums.AI;

namespace Ekip.Application.DTOs.AI;

public sealed record AiCompanionRequest(
    Guid UserId,
    Guid ConversationId,
    AIContextMode ContextMode,
    string Prompt,
    string? PersonaSummary,
    IReadOnlyList<AiCompanionHistoryItem> RecentHistory,
    IReadOnlyList<AiCandidateEkipDto> CandidateEkips);