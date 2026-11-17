using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipFeed;

public sealed record GetEkipFeedQuery(
    Guid CityId,
    EkipCategory? Category = null,
    double? ViewerLatitude = null,
    double? ViewerLongitude = null,
    double? RadiusMeters = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<EkipFeedItemDto>>;