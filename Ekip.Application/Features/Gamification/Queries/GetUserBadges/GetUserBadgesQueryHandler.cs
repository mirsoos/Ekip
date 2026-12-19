using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Gamification;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Gamification.Queries.GetUserBadges;

internal sealed class GetUserBadgesQueryHandler(
    IGamificationQueries gamificationQueries,
    IUserQueries userQueries,
    ICacheService cacheService) : IQueryHandler<GetUserBadgesQuery, IReadOnlyList<UserBadgeDto>>
{
    private static readonly TimeSpan ProfileCacheTtl = TimeSpan.FromMinutes(5);

    public async Task<Result<IReadOnlyList<UserBadgeDto>>> Handle(
        GetUserBadgesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ViewerUserId != request.TargetUserId)
        {
            var cacheKey = RedisSchemaKey.UserProfile(request.TargetUserId);
            var profile = await cacheService.GetAsync<UserProfileDto>(cacheKey, cancellationToken);
            if (profile is null)
            {
                profile = await userQueries.GetProfileByIdAsync(request.TargetUserId, cancellationToken);
                if (profile is null)
                    return UserErrors.UserNotFound;

                await cacheService.SetAsync(cacheKey, profile, ProfileCacheTtl, cancellationToken);
            }

            var relationStatus = await userQueries.GetRelationStatusAsync(
                request.ViewerUserId,
                request.TargetUserId,
                cancellationToken);

            if (relationStatus == ViewerRelationStatus.BlockedByTarget)
                return UserErrors.BlockedByUser;

            if (relationStatus == ViewerRelationStatus.BlockedByMe)
                return UserErrors.TargetUserBlocked;
        }

        var badges = await gamificationQueries.GetUserBadgesAsync(request.TargetUserId, cancellationToken);
        return Result<IReadOnlyList<UserBadgeDto>>.Success(badges);
    }
}