using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Support;

namespace Ekip.Application.Features.Support.Queries.GetUserTickets;

public sealed record GetUserTicketsQuery(
    Guid UserId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<TicketSummaryDto>>;