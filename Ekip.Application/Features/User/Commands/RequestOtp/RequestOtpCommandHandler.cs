using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.RequestOtp;

internal sealed class RequestOtpCommandHandler(
    IUserRepository userRepository,
    IOtpService otpService) : ICommandHandler<RequestOtpCommand, OtpDispatchResultDto>
{
    public async Task<Result<OtpDispatchResultDto>> Handle(
        RequestOtpCommand request,
        CancellationToken cancellationToken)
    {
        var targetResult = OtpTargetHelper.NormalizeTarget(request.Channel, request.Identifier);
        if (targetResult.IsFailure)
            return targetResult.Error;

        var normalizedTarget = targetResult.Value;
        var storageKey = OtpTargetHelper.BuildStorageKey(request.Purpose, normalizedTarget);

        if (request.Purpose == OtpPurpose.RegisterVerification)
        {
            var isTaken = await IsTargetAlreadyRegisteredAsync(request.Channel, normalizedTarget, cancellationToken);
            if (isTaken)
            {
                return request.Channel == OtpChannel.Sms
                    ? UserErrors.PhoneNumberAlreadyTaken
                    : UserErrors.EmailAlreadyTaken;
            }

            return await otpService.SendAsync(
                request.Purpose,
                request.Channel,
                normalizedTarget,
                storageKey,
                cancellationToken);
        }

        // Login and ResetPassword: Anti-Enumeration (return neutral response if account does not exist or is blocked)
        var account = await FindAccountByTargetAsync(request.Channel, normalizedTarget, cancellationToken);
        if (account is null ||
            account.AccountStatus is UserAccountStatus.Suspended or UserAccountStatus.Banned)
        {
            return otpService.CreateNeutralDispatchResponse();
        }

        if (request.Purpose == OtpPurpose.ResetPassword && account.AccountStatus != UserAccountStatus.Active)
            return otpService.CreateNeutralDispatchResponse();

        if (request.Purpose == OtpPurpose.Login && account.TwoFactorEnabled)
            return AuthErrors.PrimaryLoginRequired;

        return await otpService.SendAsync(
            request.Purpose,
            request.Channel,
            normalizedTarget,
            storageKey,
            cancellationToken);
    }

    private async Task<bool> IsTargetAlreadyRegisteredAsync(
        OtpChannel channel,
        string normalizedTarget,
        CancellationToken cancellationToken)
    {
        return channel switch
        {
            OtpChannel.Sms => await userRepository.IsPhoneNumberTakenAsync(
                PhoneNumber.Create(normalizedTarget).Value,
                cancellationToken),
            OtpChannel.Email => await userRepository.IsEmailTakenAsync(
                Email.Create(normalizedTarget).Value,
                cancellationToken),
            _ => false
        };
    }

    private async Task<UserAccount?> FindAccountByTargetAsync(
        OtpChannel channel,
        string normalizedTarget,
        CancellationToken cancellationToken)
    {
        return channel switch
        {
            OtpChannel.Sms => await userRepository.GetAccountByPhoneNumberAsync(
                PhoneNumber.Create(normalizedTarget).Value,
                cancellationToken),
            OtpChannel.Email => await userRepository.GetAccountByEmailAsync(
                Email.Create(normalizedTarget).Value,
                cancellationToken),
            _ => null
        };
    }
}
