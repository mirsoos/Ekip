using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.DTOs.AI;

public sealed record AiCandidateEkipDto(
    Guid EkipId,
    string Title,
    EkipCategory Category,
    string SubCategory,
    string LocationName,
    DateTime EventDateTimeUtc);