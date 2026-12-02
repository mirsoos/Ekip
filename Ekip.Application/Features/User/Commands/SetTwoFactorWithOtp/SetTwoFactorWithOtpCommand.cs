using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.SetTwoFactorWithOtp;

public sealed record SetTwoFactorWithOtpCommand(
    Guid UserId,
    string Code,
    bool Enable) : ICommand;