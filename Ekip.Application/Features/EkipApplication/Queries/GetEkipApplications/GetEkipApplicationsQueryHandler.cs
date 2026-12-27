using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.EkipApplication.Queries.GetEkipApplications;

internal sealed class GetEkipApplicationsQueryHandler(
    IEkipQueries ekipQueries) : IQueryHandler<GetEkipApplicationsQuery, CursorPagedResult<EkipApplicationItemDto>>
{
    public async Task<Result<CursorPagedResult<EkipApplicationItemDto>>> Handle(
        GetEkipApplicationsQuery request,
        CancellationToken cancellationToken)
    {
        var (ekipExists, isHost, page) = await ekipQueries.GetEkipApplicationsAsync(
            request.EkipId,
            request.ViewerUserId,
            request.StatusFilter,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        if (!ekipExists)
            return EkipErrors.EkipNotFound;

        if (!isHost)
            return EkipApplicationErrors.UnauthorizedHostAction;

        return page;
    }
}