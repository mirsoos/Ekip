using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.DeactivateWallet;

internal sealed class DeactivateWalletCommandHandler(
    IBillingRepository billingRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeactivateWalletCommand>
{
    public Task<Result> Handle(
        DeactivateWalletCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var wallet = await billingRepository.GetWalletByIdForUpdateAsync(request.WalletId, ct);
            if (wallet is null)
                return Result.Failure(BillingErrors.WalletNotFound);

            if (wallet.UserId != request.UserId)
                return Result.Failure(BillingErrors.WalletAccessDenied);

            var deactivateResult = wallet.Deactivate();
            if (deactivateResult.IsFailure)
                return deactivateResult;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}