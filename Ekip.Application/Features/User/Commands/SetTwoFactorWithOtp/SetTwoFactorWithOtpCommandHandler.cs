using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.SetTwoFactorWithOtp;

internal sealed class SetTwoFactorWithOtpCommandHandler(
    IUserRepository userRepository,
    IOtpService otpService,
    IUnitOfWork unitOfWork) : ICommandHandler<SetTwoFactorWithOtpCommand>
{
    public async Task<Result> Handle(
        SetTwoFactorWithOtpCommand request,
        CancellationToken cancellationToken)
    {
        var storageKey = RedisSchemaKey.OtpTwoFactor(request.UserId);
        var verifyResult = await otpService.VerifyAndConsumeAsync(storageKey, request.Code, cancellationToken);
        if (verifyResult.IsFailure)
            return verifyResult;

        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
            if (account is null)
                return Result.Failure(UserErrors.UserNotFound);

            var setResult = account.SetTwoFactor(request.Enable);
            if (setResult.IsFailure)
                return setResult;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}