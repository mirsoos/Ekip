using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Messaging.Commands.MarkAsRead;

public sealed record MarkAsReadCommand(
    Guid UserId,
    Guid ConversationId,
    Guid LastReadMessageId) : ICommand;