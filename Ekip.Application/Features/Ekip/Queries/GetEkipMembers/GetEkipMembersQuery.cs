using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipMembers;

public sealed record GetEkipMembersQuery(
    Guid EkipId,
    Guid ViewerUserId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<EkipMembersResultDto>;