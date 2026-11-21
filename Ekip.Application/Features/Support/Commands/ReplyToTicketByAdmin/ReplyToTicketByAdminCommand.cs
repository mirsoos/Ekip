using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Support.Commands.ReplyToTicketByAdmin;

public sealed record ReplyToTicketByAdminCommand(
    Guid TicketId,
    Guid AdminId,
    string MessageText,
    IReadOnlyCollection<Guid>? AttachmentAssetIds = null) : ICommand<Guid>;