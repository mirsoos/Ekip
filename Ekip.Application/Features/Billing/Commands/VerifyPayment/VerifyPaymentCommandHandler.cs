using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Application.Interfaces.Repositories.Discount;
using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.VerifyPayment;

internal sealed class VerifyPaymentCommandHandler(
    IBillingRepository billingRepository,
    IPromoCodeRepository promoCodeRepository,
    IPaymentGatewayService paymentGatewayService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<VerifyPaymentCommand, VerifyPaymentResultDto>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(20);

    public async Task<Result<VerifyPaymentResultDto>> Handle(
        VerifyPaymentCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.VerifyPaymentLock(request.AuthorityOrToken);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return BillingErrors.PaymentInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var payment = await billingRepository.GetPaymentByAuthorityForUpdateAsync(
                    request.AuthorityOrToken,
                    ct);

                if (payment is null)
                    return Result<VerifyPaymentResultDto>.Failure(BillingErrors.PaymentNotFound);

                // Idempotent replay when callback hits more than once
                if (payment.Status != PaymentStatus.Pending)
                    return Result.Success(MapResult(payment));

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                // If payment already expired before verification
                if (payment.IsExpiredAt(utcNow))
                {
                    var expireResult = payment.MarkExpired(utcNow);
                    if (expireResult.IsFailure)
                        return expireResult.Error;

                    await ReleaseResourcesOnNonSuccessAsync(payment, utcNow, ct);
                    await unitOfWork.SaveChangesAsync(ct);

                    return Result.Success(MapResult(payment));
                }

                var verifyResult = await paymentGatewayService.VerifyPaymentAsync(
                    payment.Gateway,
                    payment.AuthorityOrToken!,
                    payment.GatewayPayableAmount,
                    payment.Currency,
                    request.IsGatewayStatusOk,
                    ct);

                if (!verifyResult.IsSuccess || string.IsNullOrWhiteSpace(verifyResult.ReferenceId))
                {
                    var reason = string.IsNullOrWhiteSpace(verifyResult.FailureReason)
                        ? "Payment gateway verification failed."
                        : verifyResult.FailureReason;

                    var failResult = payment.MarkFailed(reason, utcNow);
                    if (failResult.IsFailure)
                        return failResult.Error;

                    await ReleaseResourcesOnNonSuccessAsync(payment, utcNow, ct);
                    await unitOfWork.SaveChangesAsync(ct);

                    return Result.Success(MapResult(payment));
                }

                // Hybrid payment: capture locked wallet funds and write deduction ledger
                if (payment.WalletAmountUsed > 0m && payment.WalletId.HasValue)
                {
                    var wallet = await billingRepository.GetWalletByIdForUpdateAsync(payment.WalletId.Value, ct);
                    if (wallet is null)
                        return BillingErrors.WalletNotFound;

                    var captureResult = wallet.CaptureLockedFunds(
                        payment.WalletAmountUsed,
                        WalletTransactionType.PurchaseDeduction,
                        utcNow);

                    if (captureResult.IsFailure)
                        return captureResult.Error;

                    var ledgerResult = WalletLedger.Create(
                        idempotencyKey: payment.Id,
                        walletId: wallet.Id,
                        userId: payment.UserId,
                        type: WalletTransactionType.PurchaseDeduction,
                        amountDelta: -payment.WalletAmountUsed,
                        balanceAfter: wallet.Balance,
                        currency: wallet.Currency,
                        utcNow: utcNow,
                        referenceEntityId: payment.Id,
                        description: $"Hybrid payment deduction for {payment.Purpose}");

                    if (ledgerResult.IsFailure)
                        return ledgerResult.Error;

                    billingRepository.AddLedger(ledgerResult.Value);
                }

                // Wallet top-up: credit wallet and write top-up ledger
                if (payment.Purpose == PaymentPurpose.WalletTopUp && payment.WalletId.HasValue)
                {
                    var wallet = await billingRepository.GetWalletByIdForUpdateAsync(payment.WalletId.Value, ct);
                    if (wallet is null)
                        return BillingErrors.WalletNotFound;

                    var creditResult = wallet.Credit(
                        payment.BaseAmount,
                        WalletTransactionType.DirectTopUp,
                        utcNow);

                    if (creditResult.IsFailure)
                        return creditResult.Error;

                    var ledgerResult = WalletLedger.Create(
                        idempotencyKey: payment.Id,
                        walletId: wallet.Id,
                        userId: payment.UserId,
                        type: WalletTransactionType.DirectTopUp,
                        amountDelta: payment.BaseAmount,
                        balanceAfter: wallet.Balance,
                        currency: wallet.Currency,
                        utcNow: utcNow,
                        referenceEntityId: payment.Id,
                        description: $"Direct wallet top-up via {payment.Gateway}");

                    if (ledgerResult.IsFailure)
                        return ledgerResult.Error;

                    billingRepository.AddLedger(ledgerResult.Value);
                }

                var succeedResult = payment.MarkSucceeded(verifyResult.ReferenceId, utcNow);
                if (succeedResult.IsFailure)
                    return succeedResult.Error;

                await unitOfWork.SaveChangesAsync(ct);

                return Result.Success(MapResult(payment));
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private async Task ReleaseResourcesOnNonSuccessAsync(
        PaymentTransaction payment,
        DateTime utcNow,
        CancellationToken ct)
    {
        if (payment.WalletAmountUsed > 0m && payment.WalletId.HasValue)
        {
            var wallet = await billingRepository.GetWalletByIdForUpdateAsync(payment.WalletId.Value, ct);
            if (wallet is not null)
            {
                var releaseResult = wallet.ReleaseLockedFunds(payment.WalletAmountUsed);
                if (releaseResult.IsFailure)
                    throw new InvalidOperationException(
                        $"Failed to release locked balance for payment {payment.Id:D}: {releaseResult.Error.Code}");
            }
        }

        if (payment.PromoCodeId.HasValue)
        {
            await promoCodeRepository.ReleaseAtomicallyAsync(
                payment.PromoCodeId.Value,
                utcNow,
                ct);
        }
    }

    private static VerifyPaymentResultDto MapResult(PaymentTransaction payment) => new(
        PaymentId: payment.Id,
        Status: payment.Status,
        ReferenceId: payment.ReferenceId,
        FailureReason: payment.FailureReason,
        PaidAtUtc: payment.PaidAtUtc);
}