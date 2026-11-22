namespace Ekip.Application.DTOs.AI;

public sealed record AiUserQuotaContextDto(
    int DailyLimit,
    int DbUsedToday,
    Guid? CityId,
    string? PersonaSummary,
    float[]? PersonalityVector);