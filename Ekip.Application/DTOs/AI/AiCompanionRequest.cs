using Ekip.Domain.Enums.AI;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.AI;

public sealed record AiCompanionRequest(
    Guid UserId,
    Guid ConversationId,
    AIContextMode ContextMode,
    string Prompt,
    string? PersonaSummary,
    IReadOnlyList<AiCompanionHistoryItem> RecentHistory,
    IReadOnlyList<AiCandidateEkipDto> CandidateEkips,
    string? FirstName = null,
    string? Bio = null,
    string? JobTitle = null,
    PersonalMbtiTypes? MbtiTypes = null,
    IReadOnlyList<string>? Interests = null,
    string? TimeZoneId = null);