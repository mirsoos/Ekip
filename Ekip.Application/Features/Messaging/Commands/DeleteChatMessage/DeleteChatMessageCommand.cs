using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Messaging.Commands.DeleteChatMessage;

public sealed record DeleteChatMessageCommand(
    Guid ActorUserId,
    Guid MessageId) : ICommand;