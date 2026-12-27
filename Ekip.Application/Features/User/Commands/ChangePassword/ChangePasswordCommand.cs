using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Commands.ChangePassword;

public sealed record ChangePasswordCommand(
    Guid UserId,
    Guid CurrentSessionId,
    string CurrentPassword,
    string NewPassword) : ICommand<ChangePasswordResultDto>;