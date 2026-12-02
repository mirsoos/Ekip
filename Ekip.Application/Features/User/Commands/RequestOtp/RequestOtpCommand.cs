using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.RequestOtp;

public sealed record RequestOtpCommand(
    OtpPurpose Purpose,
    OtpChannel Channel,
    string Identifier) : ICommand<OtpDispatchResultDto>;