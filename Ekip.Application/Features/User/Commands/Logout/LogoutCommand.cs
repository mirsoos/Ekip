using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.Logout;

public sealed record LogoutCommand(
    Guid UserId,
    Guid SessionId) : ICommand;