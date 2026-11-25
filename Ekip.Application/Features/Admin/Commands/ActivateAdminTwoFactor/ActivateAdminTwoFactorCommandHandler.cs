using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.ActivateAdminTwoFactor;

internal sealed class ActivateAdminTwoFactorCommandHandler(
    IAdminRepository adminRepository,
    ITotpService totpService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ActivateAdminTwoFactorCommand>
{
    public Task<Result> Handle(
        ActivateAdminTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var admin = await adminRepository.GetByIdForUpdateAsync(request.AdminId, ct);
            if (admin is null)
                return Result.Failure(AdminErrors.AccountNotFound);

            if (admin.IsTwoFactorActivated)
                return Result.Failure(AdminErrors.TwoFactorAlreadyActivated);

            if (string.IsNullOrWhiteSpace(admin.TotpSecret))
                return Result.Failure(AdminErrors.TwoFactorNotConfigured);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            if (!totpService.VerifyCode(admin.TotpSecret, request.TotpCode, utcNow))
                return Result.Failure(AdminErrors.InvalidTotpCode);

            var activateResult = admin.ActivateTwoFactor();
            if (activateResult.IsFailure)
                return activateResult;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}