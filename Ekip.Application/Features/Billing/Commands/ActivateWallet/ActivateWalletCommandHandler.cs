using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.ActivateWallet;

internal sealed class ActivateWalletCommandHandler(
    IBillingRepository billingRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ActivateWalletCommand>
{
    public Task<Result> Handle(
        ActivateWalletCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var wallet = await billingRepository.GetWalletByIdForUpdateAsync(request.WalletId, ct);
            if (wallet is null)
                return Result.Failure(BillingErrors.WalletNotFound);

            if (wallet.UserId != request.UserId)
                return Result.Failure(BillingErrors.WalletAccessDenied);

            wallet.Activate();
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
        }, cancellationToken);
    }
}