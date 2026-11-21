using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Support;
using Ekip.Application.Interfaces.Queries.Support;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Support.Queries.GetTicketDetails;

internal sealed class GetTicketDetailsQueryHandler(ITicketQueries ticketQueries)
    : IQueryHandler<GetTicketDetailsQuery, TicketDetailsDto>
{
    public async Task<Result<TicketDetailsDto>> Handle(
        GetTicketDetailsQuery request,
        CancellationToken cancellationToken)
    {
        var details = await ticketQueries.GetTicketDetailsByIdAsync(request.TicketId, cancellationToken);
        if (details is null)
            return SupportErrors.TicketNotFound;

        if (!request.IsAdminViewer && details.UserId != request.ViewerId)
            return SupportErrors.UnauthorizedTicketAccess;

        return details;
    }
}