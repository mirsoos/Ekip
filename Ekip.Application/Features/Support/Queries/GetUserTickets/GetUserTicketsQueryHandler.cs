using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Support;
using Ekip.Application.Interfaces.Queries.Support;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Support.Queries.GetUserTickets;

internal sealed class GetUserTicketsQueryHandler(ITicketQueries ticketQueries)
    : IQueryHandler<GetUserTicketsQuery, CursorPagedResult<TicketSummaryDto>>
{
    public async Task<Result<CursorPagedResult<TicketSummaryDto>>> Handle(
        GetUserTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await ticketQueries.GetUserTicketsAsync(
            request.UserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return result;
    }
}