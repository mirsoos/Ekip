using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetUserFriends;

internal sealed class GetUserFriendsQueryHandler(
    IUserQueries userQueries,
    ICacheService cacheService) : IQueryHandler<GetUserFriendsQuery, CursorPagedResult<FriendListItemDto>>
{
    private static readonly TimeSpan ProfileCacheTtl = TimeSpan.FromMinutes(5);

    public async Task<Result<CursorPagedResult<FriendListItemDto>>> Handle(
        GetUserFriendsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ViewerUserId != request.TargetUserId)
        {
            var cacheKey = RedisSchemaKey.UserProfile(request.TargetUserId);
            var targetProfile = await cacheService.GetAsync<UserProfileDto>(cacheKey, cancellationToken);
            if (targetProfile is null)
            {
                targetProfile = await userQueries.GetProfileByIdAsync(request.TargetUserId, cancellationToken);
                if (targetProfile is null)
                    return UserErrors.UserNotFound;

                await cacheService.SetAsync(cacheKey, targetProfile, ProfileCacheTtl, cancellationToken);
            }

            var relationStatus = await userQueries.GetRelationStatusAsync(
                request.ViewerUserId,
                request.TargetUserId,
                cancellationToken);

            if (relationStatus == ViewerRelationStatus.BlockedByTarget)
                return UserErrors.BlockedByUser;

            if (relationStatus == ViewerRelationStatus.BlockedByMe)
                return UserErrors.TargetUserBlocked;

            if (!targetProfile.ShowContacts)
                return UserErrors.ContactsHidden;
        }

        return await userQueries.GetUserFriendsAsync(
            request.TargetUserId,
            request.Search,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}