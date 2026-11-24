using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Commands.CreateWallet;

internal sealed class CreateWalletCommandHandler(
    IBillingRepository billingRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateWalletCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<Guid>> Handle(
        CreateWalletCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.CreateWalletLock(request.UserId, request.Currency);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return BillingErrors.WalletAlreadyExistsForCurrency;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                if (await billingRepository.HasWalletForCurrencyAsync(request.UserId, request.Currency, ct))
                    return Result<Guid>.Failure(BillingErrors.WalletAlreadyExistsForCurrency);

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;
                var hasAnyWallet = await billingRepository.HasAnyWalletAsync(request.UserId, ct);
                var shouldBeDefault = request.IsDefault || !hasAnyWallet;

                if (shouldBeDefault && hasAnyWallet)
                {
                    await billingRepository.ClearDefaultWalletForUserAsync(
                        request.UserId,
                        excludeWalletId: null,
                        utcNow,
                        ct);
                }

                var createResult = UserWallet.Create(
                    userId: request.UserId,
                    currency: request.Currency,
                    utcNow: utcNow,
                    label: request.Label,
                    isDefault: shouldBeDefault);

                if (createResult.IsFailure)
                    return createResult.Error;

                var wallet = createResult.Value;
                billingRepository.AddWallet(wallet);
                await unitOfWork.SaveChangesAsync(ct);

                return Result.Success(wallet.Id);
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}