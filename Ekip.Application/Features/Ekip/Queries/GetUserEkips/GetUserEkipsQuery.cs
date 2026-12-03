using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.Features.Ekip.Queries.GetUserEkips;

public sealed record GetUserEkipsQuery(
    Guid TargetUserId,
    Guid? ViewerUserId,
    EkipRole? RoleFilter = null,
    EkipLifecycleStatus? LifecycleStatusFilter = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<UserEkipItemDto>>;