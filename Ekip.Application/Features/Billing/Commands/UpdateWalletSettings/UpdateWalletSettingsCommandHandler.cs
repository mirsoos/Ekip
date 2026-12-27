using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.UpdateWalletSettings;

internal sealed class UpdateWalletSettingsCommandHandler(
    IBillingRepository billingRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateWalletSettingsCommand>
{
    public Task<Result> Handle(
        UpdateWalletSettingsCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var wallet = await billingRepository.GetWalletByIdForUpdateAsync(request.WalletId, ct);
            if (wallet is null)
                return Result.Failure(BillingErrors.WalletNotFound);

            if (wallet.UserId != request.UserId)
                return Result.Failure(BillingErrors.WalletAccessDenied);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (request.IsDefault.ValueOr(wallet.IsDefault) && !wallet.IsDefault)
            {
                await billingRepository.ClearDefaultWalletForUserAsync(
                    request.UserId,
                    excludeWalletId: wallet.Id,
                    utcNow,
                    ct);
            }

            var updateResult = wallet.UpdateSettings(request.Label.ValueOr(wallet.Label), request.IsDefault.ValueOr(wallet.IsDefault));
            if (updateResult.IsFailure)
                return updateResult;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}