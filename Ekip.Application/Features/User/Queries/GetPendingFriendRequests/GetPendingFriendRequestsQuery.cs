using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Queries.GetPendingFriendRequests;

public sealed record GetPendingFriendRequestsQuery(
    Guid UserId,
    FriendRequestDirection Direction = FriendRequestDirection.Incoming,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<FriendRequestItemDto>>;
