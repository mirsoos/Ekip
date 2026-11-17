using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.Features.Ekip.Commands.CreateEkip;

public sealed record CreateEkipCommand(
    Guid IdempotencyKey,
    Guid CreatorId,
    string Title,
    string Description,
    EkipCategory Category,
    string SubCategory,
    Guid CityId,
    string LocationName,
    string AddressDetail,
    double Latitude,
    double Longitude,
    bool IsDetailsPrivate,
    EkipComposition HostComposition,
    int MinMembers,
    int? MaxMembers,
    DateTime EventDateTimeUtc,
    double DurationHours,
    DateTime JoinDeadlineUtc,
    IReadOnlyCollection<EkipComposition> AllowedJoinTypes,
    EkipTargetGender TargetGender = EkipTargetGender.Any,
    int? MinAge = null,
    int? MaxAge = null,
    int? MinLevel = null,
    decimal? MinPublicScore = null,
    int? MinHonor = null,
    bool PremiumOnly = false,
    bool IsAutoAccept = false,
    decimal? EstimatedCost = null,
    Guid? RecurringEkipId = null,
    Guid? SponsoredPlaceId = null,
    IReadOnlyCollection<Guid>? HostCompanionUserIds = null,
    IReadOnlyCollection<string>? Tags = null,
    IReadOnlyCollection<Guid>? MediaAssetIds = null) : ICommand<Guid>;