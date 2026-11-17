using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UnblockUser;

public sealed record UnblockUserCommand(
    Guid ActorUserId,
    Guid TargetUserId) : ICommand;