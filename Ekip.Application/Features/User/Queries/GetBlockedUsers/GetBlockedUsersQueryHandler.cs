using System;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetBlockedUsers;

internal sealed class GetBlockedUsersQueryHandler(
    IUserQueries userQueries) : IQueryHandler<GetBlockedUsersQuery, CursorPagedResult<BlockedUserItemDto>>
{
    public async Task<Result<CursorPagedResult<BlockedUserItemDto>>> Handle(
        GetBlockedUsersQuery request,
        CancellationToken cancellationToken)
    {
        return await userQueries.GetBlockedUsersAsync(
            request.BlockerUserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}