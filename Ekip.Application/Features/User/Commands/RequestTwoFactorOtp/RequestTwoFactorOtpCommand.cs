using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.RequestTwoFactorOtp;

public sealed record RequestTwoFactorOtpCommand(
    Guid UserId,
    OtpChannel Channel) : ICommand<OtpDispatchResultDto>;