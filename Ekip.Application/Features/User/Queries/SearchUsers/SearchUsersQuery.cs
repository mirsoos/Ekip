using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.SearchUsers;

public sealed record SearchUsersQuery(
    Guid ViewerUserId,
    string Query,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<SearchUserItemDto>>;