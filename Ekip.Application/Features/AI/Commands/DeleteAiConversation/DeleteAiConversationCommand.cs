using Ekip.Application.Contracts;

namespace Ekip.Application.Features.AI.Commands.DeleteAiConversation;

public sealed record DeleteAiConversationCommand(
    Guid UserId,
    Guid ConversationId) : ICommand;