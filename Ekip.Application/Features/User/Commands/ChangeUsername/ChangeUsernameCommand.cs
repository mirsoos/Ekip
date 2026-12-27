using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.ChangeUsername;

public sealed record ChangeUsernameCommand(
    Guid UserId,
    string NewUsername) : ICommand<string>;