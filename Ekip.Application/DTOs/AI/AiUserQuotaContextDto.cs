using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.AI;

public sealed record AiUserQuotaContextDto(
    int DailyLimit,
    int DbUsedToday,
    Guid? CityId,
    string? PersonaSummary,
    float[]? PersonalityVector,
    string? FirstName = null,
    string? Bio = null,
    string? JobTitle = null,
    PersonalMbtiTypes? MbtiTypes = null,
    IReadOnlyList<string>? Interests = null,
    string? TimeZoneId = null);