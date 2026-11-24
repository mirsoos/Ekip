using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetUserActiveSessions;

internal sealed class GetUserActiveSessionsQueryHandler(
    IUserDeviceSessionQueries sessionQueries,
    TimeProvider timeProvider)
    : IQueryHandler<GetUserActiveSessionsQuery, CursorPagedResult<UserDeviceSessionDto>>
{
    public async Task<Result<CursorPagedResult<UserDeviceSessionDto>>> Handle(
        GetUserActiveSessionsQuery request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var result = await sessionQueries.GetUserActiveSessionsAsync(
            request.UserId,
            utcNow,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return result;
    }
}