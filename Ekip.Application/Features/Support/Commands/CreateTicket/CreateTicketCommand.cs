using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Support;

namespace Ekip.Application.Features.Support.Commands.CreateTicket;

public sealed record CreateTicketCommand(
    Guid IdempotencyKey,
    Guid UserId,
    string Subject,
    TicketCategory Category,
    TicketPriority Priority,
    string InitialMessageText,
    IReadOnlyCollection<Guid>? AttachmentAssetIds = null) : ICommand<Guid>;