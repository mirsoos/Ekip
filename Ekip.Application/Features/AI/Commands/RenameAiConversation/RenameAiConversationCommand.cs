using Ekip.Application.Contracts;

namespace Ekip.Application.Features.AI.Commands.RenameAiConversation;

public sealed record RenameAiConversationCommand(
    Guid UserId,
    Guid ConversationId,
    string Title) : ICommand;