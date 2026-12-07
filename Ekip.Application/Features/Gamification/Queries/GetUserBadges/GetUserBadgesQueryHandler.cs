using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;
using Ekip.Application.Interfaces.Queries.Gamification;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Gamification.Queries.GetUserBadges;

internal sealed class GetUserBadgesQueryHandler(
    IGamificationQueries gamificationQueries,
    IUserQueries userQueries) : IQueryHandler<GetUserBadgesQuery, IReadOnlyList<UserBadgeDto>>
{
    public async Task<Result<IReadOnlyList<UserBadgeDto>>> Handle(
        GetUserBadgesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ViewerUserId != request.TargetUserId)
        {
            var profile = await userQueries.GetProfileByIdAsync(request.TargetUserId, cancellationToken);
            if (profile is null)
                return UserErrors.UserNotFound;
        }

        var badges = await gamificationQueries.GetUserBadgesAsync(request.TargetUserId, cancellationToken);
        return Result<IReadOnlyList<UserBadgeDto>>.Success(badges);
    }
}
