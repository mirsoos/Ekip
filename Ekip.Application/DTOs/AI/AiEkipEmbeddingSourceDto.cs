using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.DTOs.AI;

public sealed record AiEkipEmbeddingSourceDto(
    Guid EkipId,
    Guid CityId,
    string Title,
    string Description,
    EkipCategory Category,
    string SubCategory,
    IReadOnlyList<string> Tags);