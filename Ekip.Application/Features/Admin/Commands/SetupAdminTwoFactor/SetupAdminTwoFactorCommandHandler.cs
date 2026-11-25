using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.SetupAdminTwoFactor;

internal sealed class SetupAdminTwoFactorCommandHandler(
    IAdminRepository adminRepository,
    ITotpService totpService,
    IUnitOfWork unitOfWork) : ICommandHandler<SetupAdminTwoFactorCommand, AdminTwoFactorSetupDto>
{
    private const string TotpIssuer = "EkipAdmin";

    public Task<Result<AdminTwoFactorSetupDto>> Handle(
        SetupAdminTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var admin = await adminRepository.GetByIdForUpdateAsync(request.AdminId, ct);
            if (admin is null)
                return Result<AdminTwoFactorSetupDto>.Failure(AdminErrors.AccountNotFound);

            if (admin.IsTwoFactorActivated)
                return AdminErrors.TwoFactorAlreadyActivated;

            var secret = totpService.GenerateSecret();
            var configResult = admin.ConfigureTotpSecret(secret);
            if (configResult.IsFailure)
                return configResult.Error;

            await unitOfWork.SaveChangesAsync(ct);

            var otpAuthUri = totpService.BuildOtpAuthUri(TotpIssuer, admin.Email, secret);
            return Result.Success(new AdminTwoFactorSetupDto(secret, otpAuthUri));
        }, cancellationToken);
    }
}