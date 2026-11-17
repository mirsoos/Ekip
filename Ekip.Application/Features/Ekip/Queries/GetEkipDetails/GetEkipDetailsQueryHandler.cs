using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipDetails;

internal sealed class GetEkipDetailsQueryHandler(
    IEkipQueries ekipQueries) : IQueryHandler<GetEkipDetailsQuery, EkipDetailsDto>
{
    public async Task<Result<EkipDetailsDto>> Handle(
        GetEkipDetailsQuery request,
        CancellationToken cancellationToken)
    {
        var dto = await ekipQueries.GetDetailsByIdAsync(
            request.EkipId,
            request.ViewerUserId,
            cancellationToken);

        if (dto is null)
            return EkipErrors.EkipNotFound;

        return dto;
    }
}