using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.DTOs.Ekip;

public sealed record EkipFeedItemDto(
    Guid Id,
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
    double? DistanceMeters,
    EkipComposition HostComposition,
    int MinMembers,
    int? MaxMembers,
    int ApprovedMembersCount,
    double DurationHours,
    decimal? EstimatedCost,
    DateTime EventDateTimeUtc,
    DateTime JoinDeadlineUtc,
    EkipLifecycleStatus LifecycleStatus,
    IReadOnlyList<string> Tags,
    Guid? CoverMediaAssetId);