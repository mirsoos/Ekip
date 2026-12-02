using Ekip.Application.Contracts;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.ResetPasswordWithOtp;

public sealed record ResetPasswordWithOtpCommand(
    OtpChannel Channel,
    string Identifier,
    string Code,
    string NewPassword) : ICommand;