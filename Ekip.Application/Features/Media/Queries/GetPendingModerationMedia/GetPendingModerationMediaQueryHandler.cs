using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Media;
using Ekip.Application.Mappings;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Media.Queries.GetPendingModerationMedia;

internal sealed class GetPendingModerationMediaQueryHandler(
    IMediaQueries mediaQueries,
    IObjectStorageService objectStorageService)
    : IQueryHandler<GetPendingModerationMediaQuery, CursorPagedResult<MediaAssetDto>>
{
    public async Task<Result<CursorPagedResult<MediaAssetDto>>> Handle(
        GetPendingModerationMediaQuery request,
        CancellationToken cancellationToken)
    {
        var paged = await mediaQueries.GetModerationQueueAsync(
            request.ModerationStatus,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        if (paged.Items.Count == 0)
            return paged;

        var enrichedItems = paged.Items
            .Select(item => MediaDtoMapper.WithPublicUrl(item, objectStorageService))
            .ToList();

        return new CursorPagedResult<MediaAssetDto>(enrichedItems, paged.NextCursor);
    }
}