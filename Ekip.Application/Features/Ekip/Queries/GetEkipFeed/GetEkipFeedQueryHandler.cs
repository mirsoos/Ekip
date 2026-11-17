using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipFeed;

internal sealed class GetEkipFeedQueryHandler(
    IEkipQueries ekipQueries,
    TimeProvider timeProvider) : IQueryHandler<GetEkipFeedQuery, CursorPagedResult<EkipFeedItemDto>>
{
    public async Task<Result<CursorPagedResult<EkipFeedItemDto>>> Handle(
        GetEkipFeedQuery request,
        CancellationToken cancellationToken)
    {
        return await ekipQueries.GetFeedAsync(
            request.CityId,
            request.Category,
            request.ViewerLatitude,
            request.ViewerLongitude,
            request.RadiusMeters,
            timeProvider.GetUtcNow().UtcDateTime,
            request.Cursor,
            request.PageSize,
            cancellationToken);
    }
}