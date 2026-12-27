using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Domain.Enums.EkipApplication;

namespace Ekip.Application.Features.EkipApplication.Queries.GetMyEkipApplications;

public sealed record GetMyEkipApplicationsQuery(
    Guid ApplicantUserId,
    EkipApplicationStatus? StatusFilter = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<MyEkipApplicationItemDto>>;