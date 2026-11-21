using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Support.Commands.ReplyToTicketByUser;

public sealed record ReplyToTicketByUserCommand(
    Guid TicketId,
    Guid UserId,
    string MessageText,
    IReadOnlyCollection<Guid>? AttachmentAssetIds = null) : ICommand<Guid>;