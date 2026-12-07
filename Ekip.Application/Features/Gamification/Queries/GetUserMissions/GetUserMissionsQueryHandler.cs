using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;
using Ekip.Application.Interfaces.Queries.Gamification;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Gamification.Queries.GetUserMissions;

internal sealed class GetUserMissionsQueryHandler(
    IGamificationQueries gamificationQueries,
    TimeProvider timeProvider) : IQueryHandler<GetUserMissionsQuery, IReadOnlyList<UserMissionDto>>
{
    public async Task<Result<IReadOnlyList<UserMissionDto>>> Handle(
        GetUserMissionsQuery request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var missions = await gamificationQueries.GetUserMissionsAsync(request.UserId, utcNow, cancellationToken);
        return Result<IReadOnlyList<UserMissionDto>>.Success(missions);
    }
}
