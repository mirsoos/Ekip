using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;

namespace Ekip.Application.DTOs.Ekip;
public sealed record EkipApplicationItemDto(
    Guid ApplicationId,
    Guid EkipId,
    Guid ApplicantId,
    string ApplicantUsername,
    string ApplicantFirstName,
    string ApplicantLastName,
    Guid? ApplicantAvatarAssetId,
    bool ApplicantIsFaceVerified,
    int ApplicantLevel,
    decimal ApplicantPublicScore,
    EkipComposition JoinType,
    int PartySize,
    string IntroNote,
    EkipApplicationStatus Status,
    IReadOnlyList<Guid> CompanionUserIds,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);