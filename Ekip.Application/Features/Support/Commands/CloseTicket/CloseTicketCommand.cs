using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Support.Commands.CloseTicket;

public sealed record CloseTicketCommand(
    Guid TicketId,
    Guid ActorId,
    bool IsAdmin = false) : ICommand;