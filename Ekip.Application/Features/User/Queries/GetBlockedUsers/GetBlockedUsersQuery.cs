using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.GetBlockedUsers;

public sealed record GetBlockedUsersQuery(
    Guid BlockerUserId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<BlockedUserItemDto>>;