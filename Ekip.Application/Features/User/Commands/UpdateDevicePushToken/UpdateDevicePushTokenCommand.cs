using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UpdateDevicePushToken;

public sealed record UpdateDevicePushTokenCommand(
    Guid UserId,
    Guid SessionId,
    string? FcmPushToken) : ICommand;