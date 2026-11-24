using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Application.Interfaces.Repositories.Discount;
using Ekip.Application.Interfaces.Repositories.Subscription;
using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.InitiatePayment;

internal sealed class InitiatePaymentCommandHandler(
    IBillingRepository billingRepository,
    ISubscriptionRepository subscriptionRepository,
    IPromoCodeRepository promoCodeRepository,
    IPaymentGatewayService paymentGatewayService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<InitiatePaymentCommand, InitiatePaymentResultDto>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan GatewayExpirationWindow = TimeSpan.FromMinutes(10);

    public async Task<Result<InitiatePaymentResultDto>> Handle(
        InitiatePaymentCommand request,
        CancellationToken cancellationToken)
    {
        // Fast idempotency replay check before acquiring lock
        var existingPayment = await billingRepository.GetPaymentByIdempotencyKeyAsync(
            request.IdempotencyKey,
            cancellationToken);

        if (existingPayment is not null)
        {
            if (existingPayment.UserId != request.UserId)
                return BillingErrors.PaymentAccessDenied;

            return MapExistingPayment(existingPayment);
        }

        var lockKey = RedisSchemaKey.InitiatePaymentLock(request.UserId, request.IdempotencyKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return BillingErrors.PaymentInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var replay = await billingRepository.GetPaymentByIdempotencyKeyAsync(request.IdempotencyKey, ct);
                if (replay is not null)
                {
                    return replay.UserId != request.UserId
                        ? Result<InitiatePaymentResultDto>.Failure(BillingErrors.PaymentAccessDenied)
                        : Result.Success(MapExistingPayment(replay));
                }

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                return request.Purpose switch
                {
                    PaymentPurpose.WalletTopUp => await ProcessWalletTopUpAsync(request, utcNow, ct),
                    PaymentPurpose.SubscriptionPurchase => await ProcessSubscriptionPurchaseAsync(request, utcNow, ct),
                    _ => Result<InitiatePaymentResultDto>.Failure(BillingErrors.UnsupportedPaymentPurpose)
                };
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private async Task<Result<InitiatePaymentResultDto>> ProcessWalletTopUpAsync(
        InitiatePaymentCommand request,
        DateTime utcNow,
        CancellationToken ct)
    {
        if (request.UseWalletBalance || request.RequestedWalletAmount.HasValue || request.Gateway == PaymentGateway.InternalWallet)
            return BillingErrors.WalletNotAllowedForTopUp;

        if (!string.IsNullOrWhiteSpace(request.PromoCode))
            return BillingErrors.PromoCodeNotAllowedForTopUp;

        if (!request.TopUpAmount.HasValue || Math.Round(request.TopUpAmount.Value, 2) <= 0m)
            return BillingErrors.InvalidAmount;

        var targetWalletId = request.WalletId ?? request.ReferenceEntityId;
        var wallet = await billingRepository.GetWalletByIdForUpdateAsync(targetWalletId, ct);
        if (wallet is null)
            return BillingErrors.WalletNotFound;

        if (wallet.UserId != request.UserId)
            return BillingErrors.WalletAccessDenied;

        if (!wallet.IsActive)
            return BillingErrors.WalletNotActive;

        var amount = Math.Round(request.TopUpAmount.Value, 2);
        var callbackUrl = BuildCallbackUrl(request.CallbackBaseUrl, request.Gateway);

        var gatewayResult = await paymentGatewayService.RequestPaymentAsync(
            request.Gateway,
            amount,
            wallet.Currency,
            request.IdempotencyKey,
            callbackUrl,
            ct);

        if (!gatewayResult.IsSuccess || string.IsNullOrWhiteSpace(gatewayResult.AuthorityOrToken))
            return BillingErrors.GatewayError;

        var expiresAtUtc = utcNow.Add(GatewayExpirationWindow);

        var txResult = PaymentTransaction.CreatePendingGateway(
            idempotencyKey: request.IdempotencyKey,
            userId: request.UserId,
            purpose: PaymentPurpose.WalletTopUp,
            referenceEntityId: wallet.Id,
            baseAmount: amount,
            discountAmount: 0m,
            walletAmountUsed: 0m,
            currency: wallet.Currency,
            gateway: request.Gateway,
            authorityOrToken: gatewayResult.AuthorityOrToken,
            expiresAtUtc: expiresAtUtc,
            utcNow: utcNow,
            walletId: wallet.Id);

        if (txResult.IsFailure)
            return txResult.Error;

        var payment = txResult.Value;
        billingRepository.AddPayment(payment);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new InitiatePaymentResultDto(
            PaymentId: payment.Id,
            Status: payment.Status,
            Gateway: payment.Gateway,
            BaseAmount: payment.BaseAmount,
            DiscountAmount: payment.DiscountAmount,
            WalletAmountUsed: payment.WalletAmountUsed,
            GatewayPayableAmount: payment.GatewayPayableAmount,
            Currency: payment.Currency,
            AuthorityOrToken: payment.AuthorityOrToken,
            PaymentUrl: gatewayResult.PaymentUrl,
            ExpiresAtUtc: payment.ExpiresAtUtc));
    }

    private async Task<Result<InitiatePaymentResultDto>> ProcessSubscriptionPurchaseAsync(
        InitiatePaymentCommand request,
        DateTime utcNow,
        CancellationToken ct)
    {
        var plan = await subscriptionRepository.GetPlanByIdAsync(request.ReferenceEntityId, ct);
        if (plan is null)
            return BillingErrors.SubscriptionPlanNotFound;

        if (!plan.IsActive)
            return BillingErrors.SubscriptionPlanNotActive;

        var baseAmount = Math.Round(plan.Price.Amount, 2);
        var currency = plan.Price.Currency;

        PromoCode? promoCode = null;
        var discountAmount = 0m;

        if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            promoCode = await promoCodeRepository.GetByCodeAsync(request.PromoCode, ct);
            if (promoCode is null)
                return BillingErrors.PromoCodeNotFound;

            var promoValidation = promoCode.ValidateForUser(request.UserId, utcNow);
            if (promoValidation.IsFailure)
                return promoValidation.Error;

            var discountResult = promoCode.CalculateDiscountAmount(baseAmount);
            if (discountResult.IsFailure)
                return discountResult.Error;

            discountAmount = discountResult.Value;
        }

        var netAmount = baseAmount - discountAmount;
        var useWallet = request.UseWalletBalance || request.Gateway == PaymentGateway.InternalWallet || request.RequestedWalletAmount.HasValue;

        UserWallet? wallet = null;
        var walletAmountUsed = 0m;

        if (useWallet && netAmount > 0m)
        {
            if (!request.WalletId.HasValue)
                return BillingErrors.WalletRequired;

            wallet = await billingRepository.GetWalletByIdForUpdateAsync(request.WalletId.Value, ct);
            if (wallet is null)
                return BillingErrors.WalletNotFound;

            if (wallet.UserId != request.UserId)
                return BillingErrors.WalletAccessDenied;

            if (!wallet.IsActive)
                return BillingErrors.WalletNotActive;

            if (!string.Equals(wallet.Currency, currency, StringComparison.Ordinal))
                return BillingErrors.WalletCurrencyMismatch;

            if (request.Gateway == PaymentGateway.InternalWallet)
            {
                if (wallet.AvailableBalance < netAmount)
                    return BillingErrors.InsufficientAvailableBalance;

                walletAmountUsed = netAmount;
            }
            else if (request.RequestedWalletAmount.HasValue)
            {
                var requested = Math.Round(request.RequestedWalletAmount.Value, 2);
                if (requested <= 0m || requested > netAmount)
                    return BillingErrors.InvalidAmount;

                if (wallet.AvailableBalance < requested)
                    return BillingErrors.InsufficientAvailableBalance;

                walletAmountUsed = requested;
            }
            else
            {
                walletAmountUsed = Math.Min(wallet.AvailableBalance, netAmount);
            }
        }

        var gatewayPayableAmount = netAmount - walletAmountUsed;

        if (gatewayPayableAmount > 0m && request.Gateway == PaymentGateway.InternalWallet)
            return BillingErrors.GatewayRequiredForPayableAmount;

        // Reserve promo code atomically inside the transaction
        if (promoCode is not null)
        {
            var consumed = await promoCodeRepository.TryConsumeAtomicallyAsync(
                promoCode.Id,
                request.UserId,
                utcNow,
                ct);

            if (!consumed)
                return DiscountErrors.PromoCodeUsageLimitReached;
        }

        // Case 1: Instant completion (100% promo discount or 100% internal wallet)
        if (gatewayPayableAmount == 0m)
        {
            if (walletAmountUsed > 0m && wallet is not null)
            {
                var debitResult = wallet.DebitDirectly(
                    walletAmountUsed,
                    WalletTransactionType.PurchaseDeduction,
                    utcNow);

                if (debitResult.IsFailure)
                    return debitResult.Error;
            }

            var instantTxResult = PaymentTransaction.CreateInstantSucceeded(
                idempotencyKey: request.IdempotencyKey,
                userId: request.UserId,
                purpose: PaymentPurpose.SubscriptionPurchase,
                referenceEntityId: plan.Id,
                baseAmount: baseAmount,
                discountAmount: discountAmount,
                walletAmountUsed: walletAmountUsed,
                currency: currency,
                utcNow: utcNow,
                walletId: walletAmountUsed > 0m ? wallet?.Id : null,
                promoCodeId: promoCode?.Id);

            if (instantTxResult.IsFailure)
                return instantTxResult.Error;

            var instantPayment = instantTxResult.Value;

            if (walletAmountUsed > 0m && wallet is not null)
            {
                var ledgerResult = WalletLedger.Create(
                    idempotencyKey: instantPayment.Id,
                    walletId: wallet.Id,
                    userId: request.UserId,
                    type: WalletTransactionType.PurchaseDeduction,
                    amountDelta: -walletAmountUsed,
                    balanceAfter: wallet.Balance,
                    currency: wallet.Currency,
                    utcNow: utcNow,
                    referenceEntityId: instantPayment.Id,
                    description: $"Subscription purchase: {plan.Title}");

                if (ledgerResult.IsFailure)
                    return ledgerResult.Error;

                billingRepository.AddLedger(ledgerResult.Value);
            }

            billingRepository.AddPayment(instantPayment);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(new InitiatePaymentResultDto(
                PaymentId: instantPayment.Id,
                Status: instantPayment.Status,
                Gateway: instantPayment.Gateway,
                BaseAmount: instantPayment.BaseAmount,
                DiscountAmount: instantPayment.DiscountAmount,
                WalletAmountUsed: instantPayment.WalletAmountUsed,
                GatewayPayableAmount: instantPayment.GatewayPayableAmount,
                Currency: instantPayment.Currency,
                AuthorityOrToken: null,
                PaymentUrl: null,
                ExpiresAtUtc: null));
        }

        // Case 2: External gateway or Hybrid (lock wallet funds to prevent double-spending)
        if (walletAmountUsed > 0m && wallet is not null)
        {
            var lockResult = wallet.LockFunds(walletAmountUsed);
            if (lockResult.IsFailure)
                return lockResult.Error;
        }

        var callbackUrl = BuildCallbackUrl(request.CallbackBaseUrl, request.Gateway);
        var gatewayResult = await paymentGatewayService.RequestPaymentAsync(
            request.Gateway,
            gatewayPayableAmount,
            currency,
            request.IdempotencyKey,
            callbackUrl,
            ct);

        if (!gatewayResult.IsSuccess || string.IsNullOrWhiteSpace(gatewayResult.AuthorityOrToken))
            return BillingErrors.GatewayError;

        var expiresAtUtc = utcNow.Add(GatewayExpirationWindow);

        var pendingTxResult = PaymentTransaction.CreatePendingGateway(
            idempotencyKey: request.IdempotencyKey,
            userId: request.UserId,
            purpose: PaymentPurpose.SubscriptionPurchase,
            referenceEntityId: plan.Id,
            baseAmount: baseAmount,
            discountAmount: discountAmount,
            walletAmountUsed: walletAmountUsed,
            currency: currency,
            gateway: request.Gateway,
            authorityOrToken: gatewayResult.AuthorityOrToken,
            expiresAtUtc: expiresAtUtc,
            utcNow: utcNow,
            walletId: walletAmountUsed > 0m ? wallet?.Id : null,
            promoCodeId: promoCode?.Id);

        if (pendingTxResult.IsFailure)
            return pendingTxResult.Error;

        var pendingPayment = pendingTxResult.Value;
        billingRepository.AddPayment(pendingPayment);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new InitiatePaymentResultDto(
            PaymentId: pendingPayment.Id,
            Status: pendingPayment.Status,
            Gateway: pendingPayment.Gateway,
            BaseAmount: pendingPayment.BaseAmount,
            DiscountAmount: pendingPayment.DiscountAmount,
            WalletAmountUsed: pendingPayment.WalletAmountUsed,
            GatewayPayableAmount: pendingPayment.GatewayPayableAmount,
            Currency: pendingPayment.Currency,
            AuthorityOrToken: pendingPayment.AuthorityOrToken,
            PaymentUrl: gatewayResult.PaymentUrl,
            ExpiresAtUtc: pendingPayment.ExpiresAtUtc));
    }

    private static string BuildCallbackUrl(string? callbackBaseUrl, PaymentGateway gateway)
    {
        var baseUrl = string.IsNullOrWhiteSpace(callbackBaseUrl)
            ? "https://api.ekip.app"
            : callbackBaseUrl.Trim().TrimEnd('/');

        return $"{baseUrl}/api/payments/callback/{gateway.ToString().ToLowerInvariant()}";
    }

    private static InitiatePaymentResultDto MapExistingPayment(PaymentTransaction payment)
    {
        string? paymentUrl = null;
        if (payment.Status == PaymentStatus.Pending && !string.IsNullOrWhiteSpace(payment.AuthorityOrToken))
        {
            var gatewaySlug = payment.Gateway.ToString().ToLowerInvariant();
            paymentUrl = $"https://sandbox.ekip.app/pay/{gatewaySlug}?authority={payment.AuthorityOrToken}&amount={payment.GatewayPayableAmount:0.00}&currency={payment.Currency}";
        }

        return new InitiatePaymentResultDto(
            PaymentId: payment.Id,
            Status: payment.Status,
            Gateway: payment.Gateway,
            BaseAmount: payment.BaseAmount,
            DiscountAmount: payment.DiscountAmount,
            WalletAmountUsed: payment.WalletAmountUsed,
            GatewayPayableAmount: payment.GatewayPayableAmount,
            Currency: payment.Currency,
            AuthorityOrToken: payment.AuthorityOrToken,
            PaymentUrl: paymentUrl,
            ExpiresAtUtc: payment.ExpiresAtUtc);
    }
}