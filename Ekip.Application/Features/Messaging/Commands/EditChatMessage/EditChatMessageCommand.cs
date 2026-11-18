using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Messaging.Commands.EditChatMessage;

public sealed record EditChatMessageCommand(
    Guid EditorUserId,
    Guid MessageId,
    string NewContentText) : ICommand;