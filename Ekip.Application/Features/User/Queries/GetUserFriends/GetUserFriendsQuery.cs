using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.GetUserFriends;

public sealed record GetUserFriendsQuery(
    Guid ViewerUserId,
    Guid TargetUserId,
    string? Search = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<FriendListItemDto>>;
