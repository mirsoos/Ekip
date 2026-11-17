using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.EkipApplication;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.EkipApplication.Commands.RejectEkipApplication;

internal sealed class RejectEkipApplicationCommandHandler(
    IEkipApplicationRepository ekipApplicationRepository,
    IEkipRepository ekipRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RejectEkipApplicationCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result> Handle(
        RejectEkipApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.RejectApplicationIdempotency(request.HostUserId, request.IdempotencyKey);
        var cached = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success();

        var lockKey = RedisSchemaKey.RejectApplicationLock(request.ApplicationId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var application = await ekipApplicationRepository.GetByIdAsync(request.ApplicationId, ct);
                if (application is null)
                    return EkipApplicationErrors.ApplicationNotFound;

                var ekip = await ekipRepository.GetByIdAsync(application.EkipId, ct);
                if (ekip is null)
                    return EkipErrors.EkipNotFound;

                if (ekip.CreatorId != request.HostUserId)
                    return EkipApplicationErrors.UnauthorizedHostAction;

                var rejectResult = application.Reject(request.Reason, utcNow);
                if (rejectResult.IsFailure)
                    return rejectResult.Error;

                await unitOfWork.SaveChangesAsync(ct);

                await idempotencyService.SetCachedResultAsync(
                    cacheKey,
                    "REJECTED",
                    ResultCacheTtl,
                    ct);

                return Result.Success();
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}