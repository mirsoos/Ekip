using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.SearchUsers;

internal sealed class SearchUsersQueryHandler(
    IUserQueries userQueries) : IQueryHandler<SearchUsersQuery, CursorPagedResult<SearchUserItemDto>>
{
    private const int MinQueryLength = 3;

    public async Task<Result<CursorPagedResult<SearchUserItemDto>>> Handle(
        SearchUsersQuery request,
        CancellationToken cancellationToken)
    {
        var normalized = request.Query?.Trim() ?? string.Empty;
        if (normalized.Length < MinQueryLength)
            return CursorPagedResult<SearchUserItemDto>.Empty;

        return await userQueries.SearchUsersAsync(
            request.ViewerUserId,
            normalized,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}