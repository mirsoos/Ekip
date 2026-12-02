using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.VerifyRegisterOtp;

public sealed record VerifyRegisterOtpCommand(
    OtpChannel Channel,
    string Identifier,
    string Code) : ICommand<VerifyRegisterOtpResultDto>;