using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Messaging.Commands.StartDirectConversation;

public sealed record StartDirectConversationCommand(
    Guid RequesterId,
    Guid TargetUserId) : ICommand<Guid>;