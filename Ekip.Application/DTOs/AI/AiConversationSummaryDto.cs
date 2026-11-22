using Ekip.Domain.Enums.AI;

namespace Ekip.Application.DTOs.AI;

public sealed record AiConversationSummaryDto(
    Guid Id,
    string? Title,
    AIContextMode ContextMode,
    int TotalTokensUsed,
    DateTime LastActivityAtUtc,
    DateTime CreatedAtUtc);