using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.EkipApplication.Queries.GetMyEkipApplications;

internal sealed class GetMyEkipApplicationsQueryHandler(
    IEkipQueries ekipQueries) : IQueryHandler<GetMyEkipApplicationsQuery, CursorPagedResult<MyEkipApplicationItemDto>>
{
    public async Task<Result<CursorPagedResult<MyEkipApplicationItemDto>>> Handle(
        GetMyEkipApplicationsQuery request,
        CancellationToken cancellationToken)
    {
        return await ekipQueries.GetMyEkipApplicationsAsync(
            request.ApplicantUserId,
            request.StatusFilter,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}