using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipMembers;

internal sealed class GetEkipMembersQueryHandler(
    IEkipQueries ekipQueries) : IQueryHandler<GetEkipMembersQuery, EkipMembersResultDto>
{
    public async Task<Result<EkipMembersResultDto>> Handle(
        GetEkipMembersQuery request,
        CancellationToken cancellationToken)
    {
        var result = await ekipQueries.GetEkipMembersAsync(
            request.EkipId,
            request.ViewerUserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        if (result is null)
            return EkipErrors.EkipNotFound;

        return result;
    }
}