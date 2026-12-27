using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.LoginWithOtp;

internal sealed class LoginWithOtpCommandHandler(
    IUserRepository userRepository,
    IOtpService otpService,
    IUserSessionIssuer sessionIssuer) : ICommandHandler<LoginWithOtpCommand, AuthTokensDto>
{
    public async Task<Result<AuthTokensDto>> Handle(
        LoginWithOtpCommand request,
        CancellationToken cancellationToken)
    {
        var targetResult = OtpTargetHelper.NormalizeTarget(request.Channel, request.Identifier);
        if (targetResult.IsFailure)
            return targetResult.Error;

        var normalizedTarget = targetResult.Value;
        var storageKey = RedisSchemaKey.OtpLogin(normalizedTarget);

        var verifyResult = await otpService.VerifyAndConsumeAsync(storageKey, request.Code, cancellationToken);
        if (verifyResult.IsFailure)
            return verifyResult.Error;

        var account = await FindAccountAsync(request.Channel, normalizedTarget, cancellationToken);
        if (account is null)
            return AuthErrors.InvalidCredentials;

        if (account.AccountStatus == UserAccountStatus.Suspended)
            return AuthErrors.AccountSuspended;

        if (account.AccountStatus == UserAccountStatus.Banned)
            return AuthErrors.AccountBanned;

        if (account.TwoFactorEnabled)
            return AuthErrors.PrimaryLoginRequired;

        var device = new DeviceLoginContext(
            request.DeviceId,
            request.DeviceType,
            request.DeviceName,
            request.AppVersion,
            request.FcmPushToken,
            request.IpAddress);

        return await sessionIssuer.IssueForExistingUserAsync(
            account.Id,
            device,
            AuthErrors.OtpOperationInProgress,
            beforeSessionMutation: null,
            cancellationToken);
    }

    private async Task<UserAccount?> FindAccountAsync(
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