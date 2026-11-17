using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UpdateUserInterests;

public sealed record UpdateUserInterestsCommand(
    Guid UserId,
    IReadOnlyCollection<string> Interests) : ICommand;