namespace Ekip.Application.DTOs.AI;

public sealed record AiMemoryExtractionRequest(
    Guid UserId,
    string? ExistingPersonaSummary,
    string? Bio,
    IReadOnlyList<string> Interests,
    IReadOnlyList<AiCompanionHistoryItem> NewMessages);