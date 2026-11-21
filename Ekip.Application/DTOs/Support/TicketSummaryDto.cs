using Ekip.Domain.Enums.Support;

namespace Ekip.Application.DTOs.Support;

public sealed record TicketSummaryDto(
    Guid Id,
    Guid UserId,
    string Subject,
    TicketCategory Category,
    TicketPriority Priority,
    TicketStatus Status,
    Guid? AssignedAdminId,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    DateTime? ClosedAtUtc);