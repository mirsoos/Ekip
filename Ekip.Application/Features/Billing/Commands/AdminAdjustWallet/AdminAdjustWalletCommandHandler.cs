using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.AdminAdjustWallet;

internal sealed class AdminAdjustWalletCommandHandler(
    IBillingRepository billingRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AdminAdjustWalletCommand, decimal>
{
    public Task<Result<decimal>> Handle(
        AdminAdjustWalletCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var wallet = await billingRepository.GetWalletByIdForUpdateAsync(request.WalletId, ct);
            if (wallet is null)
                return Result<decimal>.Failure(BillingErrors.WalletNotFound);

            if (await billingRepository.LedgerExistsByIdempotencyKeyAsync(request.IdempotencyKey, ct))
                return Result.Success(wallet.Balance);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var roundedDelta = Math.Round(request.AmountDelta, 2);

            var applyResult = roundedDelta > 0m
                ? wallet.Credit(roundedDelta, WalletTransactionType.AdminAdjustment, utcNow)
                : wallet.DebitDirectly(Math.Abs(roundedDelta), WalletTransactionType.AdminAdjustment, utcNow);

            if (applyResult.IsFailure)
                return applyResult.Error;

            var ledgerResult = WalletLedger.Create(
                idempotencyKey: request.IdempotencyKey,
                walletId: wallet.Id,
                userId: wallet.UserId,
                type: WalletTransactionType.AdminAdjustment,
                amountDelta: roundedDelta,
                balanceAfter: wallet.Balance,
                currency: wallet.Currency,
                utcNow: utcNow,
                referenceEntityId: request.AdminId,
                description: request.Description);

            if (ledgerResult.IsFailure)
                return ledgerResult.Error;

            billingRepository.AddLedger(ledgerResult.Value);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(wallet.Balance);
        }, cancellationToken);
    }
}