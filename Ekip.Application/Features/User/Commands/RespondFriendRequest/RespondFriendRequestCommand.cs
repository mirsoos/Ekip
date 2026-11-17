using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.RespondFriendRequest;

public sealed record RespondFriendRequestCommand(
    Guid ActorUserId,
    Guid RequesterId,
    bool Accept) : ICommand;