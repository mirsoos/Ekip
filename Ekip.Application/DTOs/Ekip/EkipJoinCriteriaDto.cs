using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.DTOs.Ekip;

public sealed record EkipJoinCriteriaDto(
    EkipTargetGender TargetGender,
    IReadOnlyList<EkipComposition> AllowedJoinTypes,
    int? MinAge,
    int? MaxAge,
    int? MinLevel,
    decimal? MinPublicScore,
    int? MinHonor,
    bool PremiumOnly,
    bool IsAutoAccept);