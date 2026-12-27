using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.ChangePassword;

internal sealed class ChangePasswordCommandHandler(
    IUserRepository userRepository,
    IUserDeviceSessionRepository sessionRepository,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ChangePasswordCommand, ChangePasswordResultDto>
{
    public async Task<Result<ChangePasswordResultDto>> Handle(
        ChangePasswordCommand request,
        CancellationToken cancellationToken)
    {
        var accountLookup = await userRepository.GetAccountByIdAsync(request.UserId, cancellationToken);
        if (accountLookup is null)
            return UserErrors.UserNotFound;

        if (accountLookup.PasswordHash is null)
            return UserErrors.PasswordNotSet;

        var isCurrentPasswordValid = await passwordHasher.VerifyAsync(
            request.CurrentPassword,
            accountLookup.PasswordHash,
            cancellationToken);

        if (!isCurrentPasswordValid)
            return UserErrors.InvalidCurrentPassword;

        var newPasswordHash = await passwordHasher.HashAsync(request.NewPassword, cancellationToken);

        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
            if (account is null)
                return Result<ChangePasswordResultDto>.Failure(UserErrors.UserNotFound);

            var setPasswordResult = account.SetPasswordHash(newPasswordHash);
            if (setPasswordResult.IsFailure)
                return Result<ChangePasswordResultDto>.Failure(setPasswordResult.Error);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var revokedOtherSessionsCount = await sessionRepository.RevokeOtherActiveByUserIdAsync(
                account.Id,
                request.CurrentSessionId,
                SessionRevokeReason.PasswordChanged,
                utcNow,
                ct);

            await unitOfWork.SaveChangesAsync(ct);
            return Result<ChangePasswordResultDto>.Success(new ChangePasswordResultDto(revokedOtherSessionsCount));
        }, cancellationToken);
    }
}