using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.SendFriendRequest;

public sealed record SendFriendRequestCommand(
    Guid RequesterId,
    Guid TargetUserId) : ICommand;