using Ekip.Application.Contracts;
using Ekip.Domain.Enums.AI;

namespace Ekip.Application.Features.AI.Commands.StartAiConversation;

public sealed record StartAiConversationCommand(
    Guid UserId,
    AIContextMode ContextMode,
    string? Title = null) : ICommand<Guid>;