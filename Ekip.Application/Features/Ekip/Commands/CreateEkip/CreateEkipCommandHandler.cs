using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Application.Features.Ekip.Commands.CreateEkip;

internal sealed class CreateEkipCommandHandler(
    IEkipRepository ekipRepository,
    IEkipMemberRepository ekipMemberRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateEkipCommand, Guid>
{
    private const int DefaultMaxActiveEkips = 3;
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<Guid>> Handle(
        CreateEkipCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.CreateEkipIdempotency(request.CreatorId, request.IdempotencyKey);
        var cachedResult = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cachedResult, "D", out var existingEkipId))
            return existingEkipId;

        var lockKey = RedisSchemaKey.CreateEkipLock(request.CreatorId, request.IdempotencyKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (!await ekipRepository.CityExistsAndActiveAsync(request.CityId, cancellationToken))
                return EkipErrors.CityNotFound;

            var activeEkipsCount = await ekipRepository.CountActiveByCreatorIdAsync(request.CreatorId, cancellationToken);
            if (activeEkipsCount >= DefaultMaxActiveEkips)
                return EkipErrors.MaxActiveEkipsLimitReached;

            var locationResult = GeoLocation.Create(request.Latitude, request.Longitude);
            if (locationResult.IsFailure)
                return locationResult.Error;

            var criteriaResult = EkipJoinCriteria.Create(
                allowedJoinTypes: request.AllowedJoinTypes,
                targetGender: request.TargetGender,
                minAge: request.MinAge,
                maxAge: request.MaxAge,
                minLevel: request.MinLevel,
                minPublicScore: request.MinPublicScore,
                minHonor: request.MinHonor,
                premiumOnly: request.PremiumOnly,
                isAutoAccept: request.IsAutoAccept);

            if (criteriaResult.IsFailure)
                return criteriaResult.Error;

            var ekipResult = Domain.Entities.Ekip.Ekip.Create(
                idempotencyKey: request.IdempotencyKey,
                creatorId: request.CreatorId,
                title: request.Title,
                description: request.Description,
                category: request.Category,
                subCategory: request.SubCategory,
                cityId: request.CityId,
                exactLocationPoint: locationResult.Value,
                locationName: request.LocationName,
                addressDetail: request.AddressDetail,
                isDetailsPrivate: request.IsDetailsPrivate,
                hostComposition: request.HostComposition,
                minMembers: request.MinMembers,
                maxMembers: request.MaxMembers,
                eventDateTimeUtc: request.EventDateTimeUtc,
                durationHours: request.DurationHours,
                joinDeadlineUtc: request.JoinDeadlineUtc,
                joinCriteria: criteriaResult.Value,
                utcNow: utcNow,
                estimatedCost: request.EstimatedCost,
                recurringEkipId: request.RecurringEkipId,
                sponsoredPlaceId: request.SponsoredPlaceId,
                hostCompanionUserIds: request.HostCompanionUserIds,
                tags: request.Tags,
                mediaAssetIds: request.MediaAssetIds);

            if (ekipResult.IsFailure)
                return ekipResult.Error;

            var hostMemberResult = EkipMember.CreateHost(
                ekipId: ekipResult.Value.Id,
                hostUserId: request.CreatorId,
                utcNow: utcNow);

            if (hostMemberResult.IsFailure)
                return hostMemberResult.Error;

            ekipRepository.Add(ekipResult.Value);
            ekipMemberRepository.Add(hostMemberResult.Value);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await idempotencyService.SetCachedResultAsync(
                cacheKey,
                ekipResult.Value.Id.ToString("D"),
                ResultCacheTtl,
                cancellationToken);

            return ekipResult.Value.Id;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}