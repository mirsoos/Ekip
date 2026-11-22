namespace Ekip.Application.DTOs.AI;

public sealed record AiQuotaConsumeResult(
    bool Allowed,
    int UsedCount,
    int RemainingCount,
    DateTime ResetAtUtc);