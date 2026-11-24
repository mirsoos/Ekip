using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.RefundPayment;

internal sealed class RefundPaymentCommandHandler(
    IBillingRepository billingRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RefundPaymentCommand, decimal>
{
    public Task<Result<decimal>> Handle(
        RefundPaymentCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var payment = await billingRepository.GetPaymentByIdForUpdateAsync(request.PaymentId, ct);
            if (payment is null)
                return Result<decimal>.Failure(BillingErrors.PaymentNotFound);

            var totalPaid = payment.WalletAmountUsed + payment.GatewayPayableAmount;

            if (payment.Status == PaymentStatus.Refunded)
                return Result.Success(totalPaid);

            if (payment.Status != PaymentStatus.Succeeded)
                return BillingErrors.InvalidPaymentStateTransition;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var refundResult = payment.MarkRefunded(utcNow);
            if (refundResult.IsFailure)
                return refundResult.Error;

            if (totalPaid > 0m)
            {
                UserWallet? wallet = null;
                if (payment.WalletId.HasValue)
                    wallet = await billingRepository.GetWalletByIdForUpdateAsync(payment.WalletId.Value, ct);

                wallet ??= await billingRepository.GetWalletByUserAndCurrencyForUpdateAsync(
                    payment.UserId,
                    payment.Currency,
                    ct);

                if (wallet is null)
                {
                    var hasAny = await billingRepository.HasAnyWalletAsync(payment.UserId, ct);
                    var createdWalletResult = UserWallet.Create(
                        userId: payment.UserId,
                        currency: payment.Currency,
                        utcNow: utcNow,
                        label: $"{payment.Currency} Wallet",
                        isDefault: !hasAny);

                    if (createdWalletResult.IsFailure)
                        return createdWalletResult.Error;

                    wallet = createdWalletResult.Value;
                    billingRepository.AddWallet(wallet);
                }
                else if (!wallet.IsActive)
                {
                    wallet.Activate();
                }

                var creditResult = wallet.Credit(totalPaid, WalletTransactionType.RefundCredit, utcNow);
                if (creditResult.IsFailure)
                    return creditResult.Error;

                var ledgerDescription = string.IsNullOrWhiteSpace(request.Description)
                    ? $"Refund for payment {payment.Id:D}"
                    : request.Description.Trim();

                var ledgerResult = WalletLedger.Create(
                    idempotencyKey: request.IdempotencyKey,
                    walletId: wallet.Id,
                    userId: payment.UserId,
                    type: WalletTransactionType.RefundCredit,
                    amountDelta: totalPaid,
                    balanceAfter: wallet.Balance,
                    currency: wallet.Currency,
                    utcNow: utcNow,
                    referenceEntityId: payment.Id,
                    description: ledgerDescription);

                if (ledgerResult.IsFailure)
                    return ledgerResult.Error;

                billingRepository.AddLedger(ledgerResult.Value);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(totalPaid);
        }, cancellationToken);
    }
}