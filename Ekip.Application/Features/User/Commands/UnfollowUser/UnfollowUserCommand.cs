using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UnfollowUser;

public sealed record UnfollowUserCommand(
    Guid ActorUserId,
    Guid TargetUserId) : ICommand;