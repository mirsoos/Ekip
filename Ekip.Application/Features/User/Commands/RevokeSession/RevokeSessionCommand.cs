using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.RevokeSession;

public sealed record RevokeSessionCommand(
    Guid UserId,
    Guid SessionId) : ICommand;