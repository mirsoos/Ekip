using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Support;

namespace Ekip.Application.Interfaces.Queries.Support;

public interface ITicketQueries
{
    Task<CursorPagedResult<TicketSummaryDto>> GetUserTicketsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<TicketDetailsDto?> GetTicketDetailsByIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default);
}