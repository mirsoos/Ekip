using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetUserProfile;

internal sealed class GetUserProfileQueryHandler(
    IUserQueries userQueries,
    ICacheService cacheService) : IQueryHandler<GetUserProfileQuery, UserProfileWithRelationDto>
{
    private static readonly TimeSpan ProfileCacheTtl = TimeSpan.FromMinutes(5);

    public async Task<Result<UserProfileWithRelationDto>> Handle(
        GetUserProfileQuery request,
        CancellationToken cancellationToken)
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

        if (request.ViewerUserId == request.TargetUserId)
            return new UserProfileWithRelationDto(profile, ViewerRelationStatus.Self);

        var relationStatus = await userQueries.GetRelationStatusAsync(
            request.ViewerUserId,
            request.TargetUserId,
            cancellationToken);

        if (relationStatus == ViewerRelationStatus.BlockedByTarget)
            return UserErrors.BlockedByUser;

        var visibleProfile = profile with
        {
            LastSeenAtUtc = profile.ShowLastSeen ? profile.LastSeenAtUtc : null,
            SocialLinks = profile.ShowContacts ? profile.SocialLinks : []
        };

        return new UserProfileWithRelationDto(visibleProfile, relationStatus);
    }
}