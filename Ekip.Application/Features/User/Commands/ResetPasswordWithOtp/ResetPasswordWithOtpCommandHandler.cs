using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.ResetPasswordWithOtp;

internal sealed class ResetPasswordWithOtpCommandHandler(
    IUserRepository userRepository,
    IUserDeviceSessionRepository sessionRepository,
    IOtpService otpService,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ResetPasswordWithOtpCommand>
{
    public async Task<Result> Handle(
        ResetPasswordWithOtpCommand request,
        CancellationToken cancellationToken)
    {
        var targetResult = OtpTargetHelper.NormalizeTarget(request.Channel, request.Identifier);
        if (targetResult.IsFailure)
            return targetResult.Error;

        var normalizedTarget = targetResult.Value;
        var storageKey = RedisSchemaKey.OtpResetPassword(normalizedTarget);

        var verifyResult = await otpService.VerifyAndConsumeAsync(storageKey, request.Code, cancellationToken);
        if (verifyResult.IsFailure)
            return verifyResult.Error;

        var accountLookup = await FindAccountAsync(request.Channel, normalizedTarget, cancellationToken);
        if (accountLookup is null)
            return AuthErrors.OtpInvalidOrExpired;

        var accountId = accountLookup.Id;
        var newPasswordHash = await passwordHasher.HashAsync(request.NewPassword, cancellationToken);

        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var account = await userRepository.GetAccountByIdForUpdateAsync(accountId, ct);
            if (account is null)
                return Result.Failure(AuthErrors.OtpInvalidOrExpired);

            var setPasswordResult = account.SetPasswordHash(newPasswordHash);
            if (setPasswordResult.IsFailure)
                return setPasswordResult;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            await sessionRepository.RevokeAllActiveByUserIdAsync(
                account.Id,
                SessionRevokeReason.PasswordChanged,
                utcNow,
                ct);

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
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