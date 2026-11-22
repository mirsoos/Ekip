namespace Ekip.Application.DTOs.AI;

public sealed record AiQuotaStatusDto(
    int UsedToday,
    int DailyLimit,
    int RemainingToday,
    DateTime ResetAtUtc);