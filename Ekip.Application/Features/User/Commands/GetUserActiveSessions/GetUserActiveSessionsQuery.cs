using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.GetUserActiveSessions;

public sealed record GetUserActiveSessionsQuery(
    Guid UserId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<UserDeviceSessionDto>>;