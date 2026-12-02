using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.RequestTwoFactorOtp;

internal sealed class RequestTwoFactorOtpCommandHandler(
    IUserRepository userRepository,
    IOtpService otpService) : ICommandHandler<RequestTwoFactorOtpCommand, OtpDispatchResultDto>
{
    public async Task<Result<OtpDispatchResultDto>> Handle(
        RequestTwoFactorOtpCommand request,
        CancellationToken cancellationToken)
    {
        var account = await userRepository.GetAccountByIdAsync(request.UserId, cancellationToken);
        if (account is null)
            return UserErrors.UserNotFound;

        if (account.AccountStatus != UserAccountStatus.Active)
            return UserErrors.AccountNotActive;

        var target = request.Channel switch
        {
            OtpChannel.Sms => account.PhoneNumber?.Value,
            OtpChannel.Email => account.Email?.Value,
            _ => null
        };

        if (string.IsNullOrWhiteSpace(target))
            return AuthErrors.TwoFactorTargetMissing;

        var storageKey = RedisSchemaKey.OtpTwoFactor(request.UserId);
        return await otpService.SendAsync(
            OtpPurpose.TwoFactor,
            request.Channel,
            target,
            storageKey,
            cancellationToken);
    }
}