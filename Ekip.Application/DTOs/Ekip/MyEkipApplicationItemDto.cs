using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;

namespace Ekip.Application.DTOs.Ekip;
public sealed record MyEkipApplicationItemDto(
    Guid ApplicationId,
    Guid EkipId,
    string EkipTitle,
    Guid? EkipCoverMediaAssetId,
    string EkipLocationName,
    DateTime EkipEventDateTimeUtc,
    EkipLifecycleStatus EkipLifecycleStatus,
    EkipComposition JoinType,
    int PartySize,
    string IntroNote,
    EkipApplicationStatus Status,
    IReadOnlyList<Guid> CompanionUserIds,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);