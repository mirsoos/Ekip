using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Domain.Enums.EkipApplication;

namespace Ekip.Application.Features.EkipApplication.Queries.GetEkipApplications;

public sealed record GetEkipApplicationsQuery(
    Guid EkipId,
    Guid ViewerUserId,
    EkipApplicationStatus? StatusFilter = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<EkipApplicationItemDto>>;