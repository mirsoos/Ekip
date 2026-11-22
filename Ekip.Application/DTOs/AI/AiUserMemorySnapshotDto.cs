using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.AI;

public sealed record AiUserMemorySnapshotDto(
    Guid UserId,
    Guid? CityId,
    Gender UserGender,
    int BirthYear,
    string? Bio,
    IReadOnlyList<string> Interests,
    int CurrentLevel,
    int TotalHonor);