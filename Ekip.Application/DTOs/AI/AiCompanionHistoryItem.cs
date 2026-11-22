namespace Ekip.Application.DTOs.AI;

public sealed record AiCompanionHistoryItem(
    bool SentByUser,
    string Content);