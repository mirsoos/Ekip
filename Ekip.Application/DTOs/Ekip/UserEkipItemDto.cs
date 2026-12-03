using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.DTOs.Ekip;

public sealed record UserEkipItemDto(
    Guid MembershipId,
    Guid EkipId,
    Guid CreatorId,
    string CreatorUsername,
    Guid? CreatorAvatarAssetId,
    string Title,
    EkipCategory Category,
    string SubCategory,
    Guid CityId,
    string LocationName,
    bool IsDetailsPrivate,
    double PublicLatitude,
    double PublicLongitude,
    EkipComposition HostComposition,
    int MinMembers,
    int? MaxMembers,
    int ApprovedMembersCount,
    double DurationHours,
    decimal? EstimatedCost,
    DateTime EventDateTimeUtc,
    DateTime JoinDeadlineUtc,
    EkipLifecycleStatus LifecycleStatus,
    EkipModerationStatus ModerationStatus,
    EkipRole MemberRole,
    AttendanceStatus AttendanceStatus,
    IReadOnlyList<string> Tags,
    Guid? CoverMediaAssetId,
    DateTime JoinedAtUtc);