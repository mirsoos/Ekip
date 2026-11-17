using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.BlockUser;

public sealed record BlockUserCommand(
    Guid BlockerId,
    Guid TargetUserId) : ICommand;