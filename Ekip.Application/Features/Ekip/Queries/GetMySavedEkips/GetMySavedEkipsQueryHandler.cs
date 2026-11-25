using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Queries.GetMySavedEkips;

internal sealed class GetMySavedEkipsQueryHandler(ISavedEkipQueries savedEkipQueries)
    : IQueryHandler<GetMySavedEkipsQuery, CursorPagedResult<SavedEkipItemDto>>
{
    public async Task<Result<CursorPagedResult<SavedEkipItemDto>>> Handle(
        GetMySavedEkipsQuery request,
        CancellationToken cancellationToken)
    {
        var page = await savedEkipQueries.GetUserSavedEkipsAsync(
            request.UserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return page;
    }
}