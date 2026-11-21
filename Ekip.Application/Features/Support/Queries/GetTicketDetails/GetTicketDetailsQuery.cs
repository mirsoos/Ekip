using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Support;

namespace Ekip.Application.Features.Support.Queries.GetTicketDetails;

public sealed record GetTicketDetailsQuery(
    Guid TicketId,
    Guid ViewerId,
    bool IsAdminViewer = false) : IQuery<TicketDetailsDto>;