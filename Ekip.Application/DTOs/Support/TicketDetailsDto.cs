using Ekip.Domain.Enums.Support;

namespace Ekip.Application.DTOs.Support;

public sealed record TicketDetailsDto(
    Guid Id,
    Guid UserId,
    string Subject,
    TicketCategory Category,
    TicketPriority Priority,
    TicketStatus Status,
    Guid? AssignedAdminId,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    DateTime? ClosedAtUtc,
    IReadOnlyCollection<TicketMessageDto> Messages);