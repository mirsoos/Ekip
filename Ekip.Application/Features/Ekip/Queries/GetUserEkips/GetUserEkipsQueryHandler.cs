using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Queries.GetUserEkips;

internal sealed class GetUserEkipsQueryHandler(
    IEkipQueries ekipQueries) : IQueryHandler<GetUserEkipsQuery, CursorPagedResult<UserEkipItemDto>>
{
    public async Task<Result<CursorPagedResult<UserEkipItemDto>>> Handle(
        GetUserEkipsQuery request,
        CancellationToken cancellationToken)
    {
        return await ekipQueries.GetUserEkipsAsync(
            request.TargetUserId,
            request.ViewerUserId,
            request.RoleFilter,
            request.LifecycleStatusFilter,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}