using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetPendingFriendRequests;

internal sealed class GetPendingFriendRequestsQueryHandler(
    IUserQueries userQueries) : IQueryHandler<GetPendingFriendRequestsQuery, CursorPagedResult<FriendRequestItemDto>>
{
    public async Task<Result<CursorPagedResult<FriendRequestItemDto>>> Handle(
        GetPendingFriendRequestsQuery request,
        CancellationToken cancellationToken)
    {
        return await userQueries.GetPendingFriendRequestsAsync(
            request.UserId,
            request.Direction,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}
